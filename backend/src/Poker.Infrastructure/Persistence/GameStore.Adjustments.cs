using System.Data;
using Microsoft.EntityFrameworkCore;
using Poker.Application.Authorization;
using Poker.Application.Financial;
using Poker.Domain.Authorization;
using Poker.Domain.Financial;
using Poker.Infrastructure.Persistence.Entities;

namespace Poker.Infrastructure.Persistence;

public sealed partial class GameStore : IAdjustments
{
    private const long MaxSafePoints = 9_007_199_254_740_991;

    public async Task<AdjustmentLedger?> ReadAdjustmentsAsync(
        ActorIdentity actor, Guid groupId, Guid gameId, CancellationToken cancellationToken)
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
        if (!await CanReadGameAsync(access, gameId, cancellationToken))
            return null;
        var canAdjust = game.State == GameState.Active && GroupAuthorizationPolicy.Evaluate(
            access.Role, GroupOperation.MakeFinancialAdjustments, access.PlayerEntryMode,
            access.OrganizerPermissions, true, access.IsArchived) == GroupAccessDecision.Allowed;
        var ledger = await BuildAdjustmentLedgerAsync(gameId, game.RowVersion, canAdjust, cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return ledger;
    }

    public Task<FinancialCommandResult<AdjustmentReceipt>> RecordAdjustmentAsync(
        ActorIdentity actor, Guid groupId, Guid gameId, AdjustmentRequest request,
        string key, string correlation, CancellationToken cancellationToken)
    {
        if (request.ExpectedVersion is <= 0 or long.MaxValue || request.ParticipantId == Guid.Empty
            || string.IsNullOrWhiteSpace(key) || key.Length > 128
            || key.Any(character => character < '!' || character > '~' || character == ','))
            throw new AdjustmentValidationException("Supply a participant, current version and a single idempotency key.");
        AdjustmentRules.ValidateReason(request.Reason);
        var linkage = request.Linkage switch
        {
            "Independent" when request.ReturnEntryId is null => AdjustmentLinkage.Independent,
            "ReturnLinked" when request.ReturnEntryId is not null && request.ReturnEntryId != Guid.Empty =>
                AdjustmentLinkage.ReturnLinked,
            _ => throw new AdjustmentValidationException("Choose independent or select a specific return."),
        };
        var scope = new FinancialCommandScope(actor, groupId, gameId,
            GroupOperation.MakeFinancialAdjustments, "game.adjustment.v1",
            key, request.ExpectedVersion, correlation);
        return commands.ExecuteAsync(
            scope,
            request,
            async (_, token) => await db.GameParticipants.AsNoTracking().AnyAsync(
                participant => participant.Id == request.ParticipantId
                    && participant.GameId == gameId && participant.GroupId == groupId, token),
            async (accountId, version, token) =>
            {
                var ledger = await BuildAdjustmentLedgerAsync(gameId, version, true, token);
                if (ledger.Totals.Count < 2 || ledger.Totals.Any(total => !total.HasReturn))
                    throw new AdjustmentValidationException("Record an explicit return for every participant before adjusting.");
                if (ledger.Totals.Any(total => (decimal)total.ReturnedPoints + total.ActiveAdjustments < 0))
                    throw new AdjustmentValidationException("Resolve negative adjusted returns before recording an adjustment.");
                var total = ledger.Totals.Single(item => item.ParticipantId == request.ParticipantId);
                if (linkage == AdjustmentLinkage.ReturnLinked
                    && !ledger.Returns.Any(item => item.EntryId == request.ReturnEntryId
                        && item.ParticipantId == request.ParticipantId))
                    throw new AdjustmentValidationException("Select an active return for this participant.");
                var signed = AdjustmentRules.Resolve(
                    ledger.Discrepancy!.Value, total.CorrectedResult!.Value, total.ReturnedPoints,
                    total.ActiveAdjustments, request.Points);
                var entry = new FinancialEntryEntity
                {
                    Id = Guid.NewGuid(),
                    GameId = gameId,
                    ParticipantId = request.ParticipantId,
                    ActorAccountId = accountId,
                    EntryType = FinancialEntryType.Adjustment,
                    PointQuantity = signed,
                    AdjustmentLinkage = linkage,
                    AdjustmentReason = request.Reason.Trim(),
                    RecordedAt = DateTimeOffset.UtcNow,
                    CorrelationId = correlation,
                };
                db.FinancialEntries.Add(entry);
                if (linkage == AdjustmentLinkage.ReturnLinked)
                    db.ReturnAdjustmentLinks.Add(new ReturnAdjustmentLinkEntity
                    {
                        GameId = gameId,
                        ReturnEntryId = request.ReturnEntryId!.Value,
                        AdjustmentEntryId = entry.Id,
                    });
                return new AdjustmentReceipt(entry.Id, entry.ParticipantId, signed,
                    entry.AdjustmentReason, linkage.ToString(), request.ReturnEntryId,
                    accountId, entry.RecordedAt, version);
            },
            cancellationToken);
    }

    public Task<FinancialCommandResult<AutoAdjustmentReceipt>> ConfirmAutoAdjustmentAsync(
        ActorIdentity actor, Guid groupId, Guid gameId, AutoAdjustmentConfirmationRequest request,
        AutoAdjustmentReview? reviewed, string key, string correlation, CancellationToken cancellationToken)
    {
        if (request.ExpectedVersion is <= 0 or long.MaxValue
            || (reviewed is not null && request.ExpectedVersion != reviewed.Version)
            || string.IsNullOrWhiteSpace(key) || key.Length > 128
            || key.Any(character => character < '!' || character > '~' || character == ',')
            || request.Links is null)
            throw new AdjustmentValidationException("Supply the reviewed version, provenance and a single idempotency key.");
        AdjustmentRules.ValidateReason(request.Reason);
        if (request.Links.Count == 0 || request.Links.Any(link => link is null)
            || request.Links.Select(link => link.ParticipantId).Distinct().Count() != request.Links.Count
            || request.Links.Any(link => link.ParticipantId == Guid.Empty
                || !((link.Linkage == "Independent" && link.ReturnEntryId is null)
                    || (link.Linkage == "ReturnLinked" && link.ReturnEntryId is not null
                        && link.ReturnEntryId != Guid.Empty))))
            throw new AdjustmentValidationException("Choose provenance for every proposed adjustment.");

        var scope = new FinancialCommandScope(actor, groupId, gameId,
            GroupOperation.MakeFinancialAdjustments, "game.auto-adjustment.v1",
            key, request.ExpectedVersion, correlation);
        return commands.ExecuteAsync(
            scope, request,
            (_, _) => Task.FromResult(true),
            async (accountId, version, token) =>
            {
                // Existing authorized, exact-payload replays return before this callback.
                if (reviewed is null)
                    throw new AdjustmentValidationException("Review a valid Auto Adjust preview first.");
                var ledger = await BuildAdjustmentLedgerAsync(gameId, request.ExpectedVersion, true, token);
                var current = AutoAdjustmentPreviewBuilder.Create(ledger);
                if (AutoAdjustmentPreviewFingerprint.Create(current) != reviewed.PreviewFingerprint)
                    throw new AdjustmentValidationException("The reviewed preview no longer matches the game.");
                var proposed = current.Lines.Where(line => line.SignedPoints != 0).ToArray();
                if (proposed.Length == 0 || request.Links.Count != proposed.Length
                    || request.Links.Any(link => !proposed.Any(line => line.ParticipantId == link.ParticipantId)))
                    throw new AdjustmentValidationException("Choose provenance for every proposed adjustment.");
                var receipts = new List<AdjustmentReceipt>();
                foreach (var line in proposed)
                {
                    var link = request.Links.Single(item => item.ParticipantId == line.ParticipantId);
                    var total = ledger.Totals.Single(item => item.ParticipantId == line.ParticipantId);
                    var signed = AdjustmentRules.Resolve(
                        current.Discrepancy, total.CorrectedResult!.Value, total.ReturnedPoints,
                        total.ActiveAdjustments, Math.Abs(line.SignedPoints));
                    if (signed != line.SignedPoints)
                        throw new AdjustmentValidationException("A proposed adjustment is no longer eligible.");
                    if (link.Linkage == "ReturnLinked" && !ledger.Returns.Any(item =>
                        item.EntryId == link.ReturnEntryId && item.ParticipantId == line.ParticipantId))
                        throw new AdjustmentValidationException("Select an active return for each linked adjustment.");
                    var linkage = link.Linkage == "Independent"
                        ? AdjustmentLinkage.Independent : AdjustmentLinkage.ReturnLinked;
                    var entry = new FinancialEntryEntity
                    {
                        Id = Guid.NewGuid(),
                        GameId = gameId,
                        ParticipantId = line.ParticipantId,
                        ActorAccountId = accountId,
                        EntryType = FinancialEntryType.Adjustment,
                        PointQuantity = signed,
                        AdjustmentLinkage = linkage,
                        AdjustmentReason = request.Reason.Trim(),
                        RecordedAt = DateTimeOffset.UtcNow,
                        CorrelationId = correlation,
                    };
                    db.FinancialEntries.Add(entry);
                    if (linkage == AdjustmentLinkage.ReturnLinked)
                        db.ReturnAdjustmentLinks.Add(new ReturnAdjustmentLinkEntity
                        {
                            GameId = gameId,
                            ReturnEntryId = link.ReturnEntryId!.Value,
                            AdjustmentEntryId = entry.Id,
                        });
                    receipts.Add(new AdjustmentReceipt(entry.Id, entry.ParticipantId, signed,
                        entry.AdjustmentReason, linkage.ToString(), link.ReturnEntryId,
                        accountId, entry.RecordedAt, version));
                }
                return new AutoAdjustmentReceipt(version, receipts);
            }, cancellationToken);
    }

    private async Task<AdjustmentLedger> BuildAdjustmentLedgerAsync(
        Guid gameId, long version, bool canAdjust, CancellationToken token)
    {
        var participants = await db.GameParticipants.AsNoTracking()
            .Where(item => item.GameId == gameId).OrderBy(item => item.JoinOrder)
            .Select(item => item.Id).ToArrayAsync(token);
        var reversed = await db.FinancialReversals.AsNoTracking()
            .Where(item => item.GameId == gameId).Select(item => item.OriginalEntryId)
            .ToArrayAsync(token);
        var reversedIds = reversed.ToHashSet();
        var entries = await db.FinancialEntries.AsNoTracking()
            .Where(item => item.GameId == gameId && (item.EntryType == FinancialEntryType.BuyIn
                || item.EntryType == FinancialEntryType.Return || item.EntryType == FinancialEntryType.Adjustment))
            .OrderBy(item => item.RecordedAt).ThenBy(item => item.Id)
            .ToArrayAsync(token);
        foreach (var entry in entries)
            _ = SafePoints(entry.PointQuantity);
        var links = await db.ReturnAdjustmentLinks.AsNoTracking()
            .Where(item => item.GameId == gameId).ToArrayAsync(token);
        var active = entries.Where(item => !reversedIds.Contains(item.Id)).ToArray();
        var totals = participants.Select(participant =>
        {
            var own = active.Where(item => item.ParticipantId == participant).ToArray();
            var issued = SafePoints(own.Where(item => item.EntryType == FinancialEntryType.BuyIn)
                .Sum(item => (decimal)item.PointQuantity));
            var returned = SafePoints(own.Where(item => item.EntryType == FinancialEntryType.Return)
                .Sum(item => (decimal)item.PointQuantity));
            var adjustment = SafePoints(own.Where(item => item.EntryType == FinancialEntryType.Adjustment)
                .Sum(item => (decimal)item.PointQuantity));
            var hasReturn = own.Any(item => item.EntryType == FinancialEntryType.Return);
            long? original = hasReturn ? SafePoints((decimal)returned - issued) : null;
            long? corrected = original.HasValue ? SafePoints((decimal)original.Value + adjustment) : null;
            return new AdjustmentTotal(participant, hasReturn, issued, returned, original, adjustment, corrected);
        }).ToArray();
        long? discrepancy = totals.Length >= 2 && totals.All(item => item.HasReturn)
            ? SafePoints(totals.Sum(item =>
                (decimal)item.IssuedPoints - item.ReturnedPoints - item.ActiveAdjustments))
            : null;
        var returns = active.Where(item => item.EntryType == FinancialEntryType.Return)
            .Select(item => new AdjustmentReturn(item.Id, item.ParticipantId, item.PointQuantity, item.RecordedAt))
            .ToArray();
        var history = entries.Where(item => item.EntryType == FinancialEntryType.Adjustment)
            .Select(item =>
            {
                var linked = links.Where(link => link.AdjustmentEntryId == item.Id).ToArray();
                if (linked.Length > 1)
                    throw new AdjustmentValidationException("Adjustment provenance is inconsistent.");
                return new AdjustmentRecord(item.Id, item.ParticipantId, item.PointQuantity,
                    item.AdjustmentReason, item.AdjustmentLinkage?.ToString(),
                    linked.Length == 1 ? linked[0].ReturnEntryId : null,
                    item.ActorAccountId, item.RecordedAt, reversedIds.Contains(item.Id));
            }).ToArray();
        return new AdjustmentLedger(version, canAdjust, discrepancy, totals, returns, history);
    }

    private static long SafePoints(decimal points)
    {
        if (points is < -MaxSafePoints or > MaxSafePoints)
            throw new AdjustmentValidationException("Point totals exceed the supported safe range.");
        return (long)points;
    }
}
