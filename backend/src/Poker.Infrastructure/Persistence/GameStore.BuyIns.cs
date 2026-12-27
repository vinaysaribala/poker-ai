using System.Data;
using Microsoft.EntityFrameworkCore;
using Poker.Application.Authorization;
using Poker.Application.Financial;
using Poker.Application.Games;
using Poker.Domain.Authorization;
using Poker.Domain.Financial;
using Poker.Infrastructure.Persistence.Entities;

namespace Poker.Infrastructure.Persistence;

public sealed partial class GameStore
{
    private async Task<bool> SettingsLockedAsync(Guid gameId, CancellationToken ct)
    {
        var target = gameId.ToString("N");

        var reversedIds = await db.FinancialReversals.AsNoTracking()
            .Where(reversal => reversal.GameId == gameId)
            .Select(reversal => reversal.OriginalEntryId)
            .ToArrayAsync(ct);
        var activeFinancialEntry = await db.FinancialEntries.AnyAsync(
            entry => entry.GameId == gameId
                && entry.EntryType != FinancialEntryType.Reversal
                && !reversedIds.Contains(entry.Id),
            ct);
        var activeInstructions = await db.SettlementInstructions
            .Join(db.SettlementProposals,
                instruction => instruction.ProposalId,
                proposal => proposal.Id,
                (instruction, proposal) => new { instruction.GameId, proposal.Status })
            .AnyAsync(item => item.GameId == gameId
                && item.Status != SettlementProposalStatus.Cancelled,
                ct);
        return activeFinancialEntry || activeInstructions
            || await db.AuditEvents.AnyAsync(e => e.Target == target && e.Operation == "game.end", ct);
    }

    public async Task<BuyInLedger?> ReadAsync(ActorIdentity actor, Guid groupId, Guid gameId, CancellationToken ct)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.RepeatableRead, ct);
        var access = await membershipStore.GetAccessStateAsync(actor, groupId, ct);
        if (access is null) return null;
        var game = await db.Games.AsNoTracking().SingleOrDefaultAsync(
            g => g.Id == gameId && g.GroupId == groupId, ct);
        if (game is null) return null;

        bool Allowed(GroupOperation operation) => GroupAuthorizationPolicy.Evaluate(
            access.Role, operation, access.PlayerEntryMode, access.OrganizerPermissions,
            true, access.IsArchived) == GroupAccessDecision.Allowed;
        var active = game.State == GameState.Active;
        var canConfigure = active && Allowed(GroupOperation.CreateGames) && !await SettingsLockedAsync(gameId, ct);
        var canRecord = active && Allowed(GroupOperation.RecordBuyInsAndReturns);
        var all = Allowed(GroupOperation.ReadGroupData);
        var participants = await db.GameParticipants.AsNoTracking()
            .Where(p => p.GameId == gameId && (all || p.Profile.AccountId == access.AccountId))
            .Select(p => p.Id).ToArrayAsync(ct);
        if (!all && participants.Length == 0) return null;
        var reversedIds = await db.FinancialReversals.AsNoTracking()
            .Where(reversal => reversal.GameId == gameId)
            .Select(reversal => reversal.OriginalEntryId)
            .ToArrayAsync(ct);
        var issued = await db.FinancialEntries.AsNoTracking()
            .Where(e => e.GameId == gameId && e.EntryType == FinancialEntryType.BuyIn
                && participants.Contains(e.ParticipantId) && !reversedIds.Contains(e.Id))
            .GroupBy(e => e.ParticipantId)
            .Select(g => new { Id = g.Key, Points = g.Sum(e => e.PointQuantity) })
            .ToDictionaryAsync(x => x.Id, x => x.Points, ct);
        var price = SettlementMoney.ToMinorUnits(game.BuyInAmount, 2);
        var totals = participants.Select(id =>
        {
            var points = issued.GetValueOrDefault(id);
            var halves = points / (game.PointsPerBuyIn / 2);
            var purchase = new Purchase(points, checked(halves * price));
            return new BuyInTotal(id, halves, points, purchase.Amount);
        }).ToArray();
        await transaction.CommitAsync(ct);
        return new BuyInLedger(game.RowVersion, game.BuyInCapHalves, canConfigure, canRecord, totals);
    }

    public async Task<GameResult<GameView>> ConfigureAsync(ActorIdentity actor, Guid groupId, Guid gameId,
        BuyInSettings settings, string correlation, CancellationToken ct)
    {
        var price = BuyInRules.Price(settings.Amount, settings.PointsPerBuyIn, settings.CapHalves);
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        var (group, account, membership) = await LockAccessAsync(actor, groupId, ct);
        if (group is null || account is null || membership is null) return new(GameCommandStatus.NotFound);
        if (GroupAuthorizationPolicy.Evaluate(membership.Role, GroupOperation.CreateGames,
            group.PlayerEntryMode, membership.OrganizerPermissions, true, group.IsArchived) != GroupAccessDecision.Allowed)
            return new(GameCommandStatus.Forbidden);
        var game = await db.Games.SingleOrDefaultAsync(g => g.Id == gameId && g.GroupId == groupId, ct);
        if (game is null) return new(GameCommandStatus.NotFound);
        if (game.State != GameState.Active || game.RowVersion != settings.ExpectedVersion
            || game.RowVersion == long.MaxValue || await SettingsLockedAsync(gameId, ct))
            return new(GameCommandStatus.Conflict);

        game.BuyInAmount = price / 100m;
        game.PointsPerBuyIn = settings.PointsPerBuyIn;
        game.BuyInCapHalves = settings.CapHalves;
        if (db.Entry(game).State == EntityState.Modified)
        {
            // The DbContext advances the game version once on SaveChanges.
            var version = game.RowVersion + 1;
            if (!RealtimeOutboxWriter.TryRecord(db, group, "game", gameId, version))
                return new(GameCommandStatus.Conflict);
            Audit(account.Id, groupId, "game.buy-in-settings", gameId, version, correlation);
            await db.SaveChangesAsync(ct);
        }
        await transaction.CommitAsync(ct);
        return new(GameCommandStatus.Succeeded, (await ViewsAsync([game], ct))[0]);
    }

    public Task<FinancialCommandResult<BuyInReceipt>> RecordAsync(ActorIdentity actor, Guid groupId, Guid gameId,
        BuyInRequest request, string key, string correlation, CancellationToken ct)
    {
        if (request.ExpectedVersion is <= 0 or long.MaxValue || request.ParticipantId == Guid.Empty
            || string.IsNullOrWhiteSpace(key) || key.Length > 128 || key.Any(c => c < '!' || c > '~' || c == ','))
            throw new BuyInValidationException("Supply a participant, current version and a single idempotency key.");
        var scope = new FinancialCommandScope(actor, groupId, gameId,
            GroupOperation.RecordBuyInsAndReturns, "game.buy-in.v1", key, request.ExpectedVersion, correlation);
        return commands.ExecuteAsync(scope, request,
            async (accountId, token) =>
            {
                var access = await membershipStore.GetAccessStateAsync(actor, groupId, token);
                return access is not null && await db.GameParticipants.AsNoTracking().AnyAsync(
                    p => p.Id == request.ParticipantId && p.GameId == gameId && p.GroupId == groupId
                        && (access.Role != GroupRole.Player || p.Profile.AccountId == accountId), token);
            },
            async (accountId, version, token) =>
            {
                // TXN-01 has acquired the version and group lock before we read capacity.
                var game = await db.Games.AsNoTracking().SingleAsync(g => g.Id == gameId, token);
                var reversedIds = await db.FinancialReversals.AsNoTracking()
                    .Where(reversal => reversal.GameId == gameId)
                    .Select(reversal => reversal.OriginalEntryId)
                    .ToArrayAsync(token);
                var issued = await db.FinancialEntries.Where(e => e.GameId == gameId
                    && e.ParticipantId == request.ParticipantId
                    && e.EntryType == FinancialEntryType.BuyIn
                    && !reversedIds.Contains(e.Id))
                    .SumAsync(e => e.PointQuantity, token);
                var purchase = BuyInRules.Calculate(request.Halves, SettlementMoney.ToMinorUnits(game.BuyInAmount, 2),
                    game.PointsPerBuyIn, issued, game.BuyInCapHalves);
                var entry = new FinancialEntryEntity
                {
                    Id = Guid.NewGuid(),
                    GameId = gameId,
                    ParticipantId = request.ParticipantId,
                    ActorAccountId = accountId,
                    EntryType = FinancialEntryType.BuyIn,
                    MinorUnitAmount = purchase.HalfMinorUnits / 2,
                    HasHalfMinorUnit = purchase.HalfMinorUnits % 2 != 0,
                    PointQuantity = purchase.Points,
                    RecordedAt = DateTimeOffset.UtcNow,
                    CorrelationId = correlation,
                };
                db.FinancialEntries.Add(entry);
                return new BuyInReceipt(entry.Id, entry.ParticipantId, request.Halves, entry.PointQuantity,
                    purchase.Amount, game.CurrencyCode, entry.RecordedAt, version);
            }, ct);
    }
}
