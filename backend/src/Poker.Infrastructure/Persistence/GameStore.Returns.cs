using System.Data;
using Microsoft.EntityFrameworkCore;
using Poker.Application.Authorization;
using Poker.Application.Financial;
using Poker.Domain.Authorization;
using Poker.Domain.Financial;
using Poker.Infrastructure.Persistence.Entities;

namespace Poker.Infrastructure.Persistence;

public sealed partial class GameStore : IReturns
{
    public async Task<ReturnLedger?> ReadReturnsAsync(
        ActorIdentity actor,
        Guid groupId,
        Guid gameId,
        CancellationToken cancellationToken)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(
            IsolationLevel.RepeatableRead, cancellationToken);
        var access = await membershipStore.GetAccessStateAsync(actor, groupId, cancellationToken);
        if (access is null)
            return null;

        var game = await db.Games.AsNoTracking().SingleOrDefaultAsync(
            item => item.Id == gameId && item.GroupId == groupId, cancellationToken);
        if (game is null)
            return null;

        bool Allowed(GroupOperation operation) => GroupAuthorizationPolicy.Evaluate(
            access.Role,
            operation,
            access.PlayerEntryMode,
            access.OrganizerPermissions,
            true,
            access.IsArchived) == GroupAccessDecision.Allowed;

        var canReadAll = Allowed(GroupOperation.ReadGroupData);
        var participants = await db.GameParticipants.AsNoTracking()
            .Where(item => item.GameId == gameId
                && (canReadAll || item.Profile.AccountId == access.AccountId))
            .OrderBy(item => item.JoinOrder)
            .Select(item => new { item.Id, item.JoinOrder })
            .ToArrayAsync(cancellationToken);
        if (!canReadAll && participants.Length == 0)
            return null;

        var participantIds = participants.Select(item => item.Id).ToArray();
        var reversedIds = await db.FinancialReversals.AsNoTracking()
            .Where(reversal => reversal.GameId == gameId)
            .Select(reversal => reversal.OriginalEntryId)
            .ToArrayAsync(cancellationToken);
        var returnedPoints = await db.FinancialEntries.AsNoTracking()
            .Where(entry => entry.GameId == gameId
                && entry.EntryType == FinancialEntryType.Return
                && participantIds.Contains(entry.ParticipantId)
                && !reversedIds.Contains(entry.Id))
            .GroupBy(entry => entry.ParticipantId)
            .Select(group => new { ParticipantId = group.Key, Points = group.Sum(entry => entry.PointQuantity) })
            .ToDictionaryAsync(item => item.ParticipantId, item => item.Points, cancellationToken);

        var totals = participants.Select(participant =>
        {
            var hasRecordedReturn = returnedPoints.TryGetValue(participant.Id, out var points);
            var conversion = ReturnRules.Resolve(
                hasRecordedReturn ? points : 0,
                null,
                game.PointsPerBuyIn,
                0);
            return new ReturnTotal(
                participant.Id,
                hasRecordedReturn,
                conversion.Points,
                conversion.BuyInUnits,
                conversion.IsApproximate);
        }).ToArray();

        var ledger = new ReturnLedger(
            game.RowVersion,
            game.State == GameState.Active && Allowed(GroupOperation.RecordBuyInsAndReturns),
            totals);
        await transaction.CommitAsync(cancellationToken);
        return ledger;
    }

    public Task<FinancialCommandResult<ReturnReceipt>> RecordReturnAsync(
        ActorIdentity actor,
        Guid groupId,
        Guid gameId,
        ReturnRequest request,
        string key,
        string correlation,
        CancellationToken cancellationToken)
    {
        if (request.ExpectedVersion is <= 0 or long.MaxValue
            || request.ParticipantId == Guid.Empty
            || string.IsNullOrWhiteSpace(key)
            || key.Length > 128
            || key.Any(character => character < '!' || character > '~' || character == ','))
        {
            throw new ReturnValidationException("Supply a participant, current version and a single idempotency key.");
        }

        ReturnPurpose? purpose = request.Purpose switch
        {
            null => null,
            "EarlyDeparture" => ReturnPurpose.EarlyDeparture,
            "Other" => ReturnPurpose.Other,
            _ => throw new ReturnValidationException("Select a valid return purpose."),
        };

        var scope = new FinancialCommandScope(
            actor,
            groupId,
            gameId,
            GroupOperation.RecordBuyInsAndReturns,
            "game.return.v1",
            key,
            request.ExpectedVersion,
            correlation);

        return commands.ExecuteAsync(
            scope,
            request,
            async (accountId, token) =>
            {
                var access = await membershipStore.GetAccessStateAsync(actor, groupId, token);
                return access is not null && await db.GameParticipants.AsNoTracking().AnyAsync(
                    participant => participant.Id == request.ParticipantId
                        && participant.GameId == gameId
                        && participant.GroupId == groupId
                        && (access.Role != GroupRole.Player
                            || participant.Profile.AccountId == accountId),
                    token);
            },
            async (accountId, version, token) =>
            {
                if (purpose is null)
                    throw new ReturnValidationException("Select a valid return purpose.");
                var game = await db.Games.AsNoTracking().SingleAsync(
                    item => item.Id == gameId && item.GroupId == groupId, token);
                var reversedIds = await db.FinancialReversals.AsNoTracking()
                    .Where(reversal => reversal.GameId == gameId)
                    .Select(reversal => reversal.OriginalEntryId)
                    .ToArrayAsync(token);
                var previouslyReturned = await db.FinancialEntries
                    .Where(entry => entry.GameId == gameId
                        && entry.ParticipantId == request.ParticipantId
                        && entry.EntryType == FinancialEntryType.Return
                        && !reversedIds.Contains(entry.Id))
                    .SumAsync(entry => entry.PointQuantity, token);
                var conversion = ReturnRules.Resolve(
                    request.Points,
                    request.BuyInUnits,
                    game.PointsPerBuyIn,
                    previouslyReturned);
                var entry = new FinancialEntryEntity
                {
                    Id = Guid.NewGuid(),
                    GameId = gameId,
                    ParticipantId = request.ParticipantId,
                    ActorAccountId = accountId,
                    EntryType = FinancialEntryType.Return,
                    PointQuantity = conversion.Points,
                    ReturnPurpose = purpose,
                    RecordedAt = DateTimeOffset.UtcNow,
                    CorrelationId = correlation,
                };
                db.FinancialEntries.Add(entry);
                return new ReturnReceipt(
                    entry.Id,
                    entry.ParticipantId,
                    conversion.Points,
                    conversion.BuyInUnits,
                    conversion.IsApproximate,
                    entry.RecordedAt,
                    version);
            },
            cancellationToken);
    }
}
