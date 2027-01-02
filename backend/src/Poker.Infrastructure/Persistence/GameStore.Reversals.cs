using System.Data;
using Microsoft.EntityFrameworkCore;
using Poker.Application.Authorization;
using Poker.Application.Financial;
using Poker.Application.Games;
using Poker.Domain.Authorization;
using Poker.Domain.Financial;
using Poker.Infrastructure.Persistence.Entities;

namespace Poker.Infrastructure.Persistence;

public sealed partial class GameStore : IReversals
{
    public async Task<ReversalLedger?> ReadReversalsAsync(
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
        if (!await CanReadGameAsync(access, gameId, cancellationToken))
            return null;
        var canReverseTransactions = game.State == GameState.Active
            && GroupAuthorizationPolicy.Evaluate(
                access.Role, GroupOperation.ReverseTransactions, access.PlayerEntryMode,
                access.OrganizerPermissions, true, access.IsArchived) == GroupAccessDecision.Allowed;
        var canReverseAdjustments = game.State == GameState.Active
            && GroupAuthorizationPolicy.Evaluate(
                access.Role, GroupOperation.MakeFinancialAdjustments, access.PlayerEntryMode,
                access.OrganizerPermissions, true, access.IsArchived) == GroupAccessDecision.Allowed;
        var linkedReturns = canReverseTransactions && !canReverseAdjustments
            ? await db.ReturnAdjustmentLinks.AsNoTracking()
                .Where(link => link.GameId == gameId)
                .Select(link => link.ReturnEntryId)
                .Distinct()
                .ToArrayAsync(cancellationToken)
            : [];
        var linkedReturnIds = linkedReturns.ToHashSet();
        var reversals = await (from reversal in db.FinancialReversals.AsNoTracking()
                               join entry in db.FinancialEntries.AsNoTracking()
                                   on reversal.ReversalEntryId equals entry.Id
                               where reversal.GameId == gameId
                               orderby entry.RecordedAt, entry.Id
                               select new
                               {
                                   reversal.OriginalEntryId,
                                   reversal.ReversalEntryId,
                                   reversal.OriginalEntryType,
                                   reversal.Reason,
                                   entry.ActorAccountId,
                                   entry.RecordedAt,
                               }).ToArrayAsync(cancellationToken);
        var records = reversals.Select(reversal => new ReversalRecord(
            reversal.OriginalEntryId,
            reversal.ReversalEntryId,
            reversal.OriginalEntryType.ToString(),
            reversal.Reason,
            reversal.ActorAccountId,
            reversal.RecordedAt)).ToArray();
        var reversedIds = reversals.Select(reversal => reversal.OriginalEntryId).ToHashSet();
        var entries = await db.FinancialEntries.AsNoTracking()
            .Where(entry => entry.GameId == gameId
                && (entry.EntryType == FinancialEntryType.BuyIn
                    || entry.EntryType == FinancialEntryType.Return
                    || entry.EntryType == FinancialEntryType.Expense
                    || entry.EntryType == FinancialEntryType.Adjustment)
                && !reversedIds.Contains(entry.Id))
            .OrderBy(entry => entry.RecordedAt)
            .ThenBy(entry => entry.Id)
            .Select(entry => new
            {
                entry.Id,
                entry.ParticipantId,
                entry.EntryType,
                entry.PointQuantity,
                entry.MinorUnitAmount,
                entry.HasHalfMinorUnit,
                entry.RecordedAt,
            })
            .ToArrayAsync(cancellationToken);
        var reversibleEntries = entries.Select(entry => new ReversibleEntry(
            entry.Id,
            entry.ParticipantId,
            entry.EntryType.ToString(),
            entry.PointQuantity,
            entry.MinorUnitAmount,
            entry.HasHalfMinorUnit,
            entry.RecordedAt,
            entry.EntryType == FinancialEntryType.Adjustment
                ? canReverseAdjustments
                : canReverseTransactions
                    && (entry.EntryType != FinancialEntryType.Return
                        || canReverseAdjustments || !linkedReturnIds.Contains(entry.Id))))
            .ToArray();
        await transaction.CommitAsync(cancellationToken);
        return new ReversalLedger(
            game.RowVersion, canReverseTransactions || canReverseAdjustments, reversibleEntries, records);
    }

    public Task<FinancialCommandResult<ReversalReceipt>> ReverseAsync(
        ActorIdentity actor,
        Guid groupId,
        Guid gameId,
        ReversalRequest request,
        string key,
        string correlation,
        CancellationToken cancellationToken)
    {
        if (request.ExpectedVersion <= 0
            || request.ExpectedVersion == long.MaxValue
            || request.ParticipantId == Guid.Empty
            || request.OriginalEntryId == Guid.Empty
            || string.IsNullOrWhiteSpace(key)
            || key.Length > 128
            || key.Any(character => character < '!' || character > '~' || character == ','))
        {
            throw new ReversalValidationException(
                "Supply an entry, participant, current version and a single idempotency key.");
        }
        ReversalRules.ValidateReason(request.Reason);
        var scope = new FinancialCommandScope(
            actor,
            groupId,
            gameId,
            GroupOperation.ReverseTransactions,
            "game.financial-reversal.v1",
            key,
            request.ExpectedVersion,
            correlation);
        return commands.ExecuteAsync(
            scope,
            request,
            async (_, token) =>
            {
                var original = await db.FinancialEntries.AsNoTracking().SingleOrDefaultAsync(
                    entry => entry.Id == request.OriginalEntryId
                        && entry.GameId == gameId
                        && entry.ParticipantId == request.ParticipantId,
                    token);
                if (original is null
                    || original.EntryType is not (FinancialEntryType.BuyIn
                        or FinancialEntryType.Return
                        or FinancialEntryType.Expense
                        or FinancialEntryType.Adjustment))
                    return false;

                var access = await membershipStore.GetAccessStateAsync(actor, groupId, token);
                if (access is null)
                    return false;
                bool allowed(GroupOperation operation) => GroupAuthorizationPolicy.Evaluate(
                    access.Role, operation, access.PlayerEntryMode, access.OrganizerPermissions,
                    true, access.IsArchived) == GroupAccessDecision.Allowed;
                if (original.EntryType == FinancialEntryType.Adjustment)
                    return allowed(GroupOperation.MakeFinancialAdjustments);
                if (!allowed(GroupOperation.ReverseTransactions))
                    return false;
                if (original.EntryType == FinancialEntryType.Return)
                {
                    var linkedIds = await db.ReturnAdjustmentLinks.AsNoTracking()
                        .Where(link => link.GameId == gameId && link.ReturnEntryId == original.Id)
                        .Select(link => link.AdjustmentEntryId)
                        .ToArrayAsync(token);
                    if (linkedIds.Length != 0
                        && await db.FinancialEntries.AsNoTracking().AnyAsync(
                            entry => entry.GameId == gameId
                                && linkedIds.Contains(entry.Id)
                                && entry.EntryType == FinancialEntryType.Adjustment,
                            token)
                        && !allowed(GroupOperation.MakeFinancialAdjustments))
                        return false;
                }
                return true;
            },
            async (accountId, version, token) =>
            {
                var originals = await db.FinancialEntries
                    .Where(entry => entry.Id == request.OriginalEntryId
                        && entry.GameId == gameId
                        && entry.ParticipantId == request.ParticipantId)
                    .ToArrayAsync(token);
                var original = originals.Single();
                if (original.EntryType is not (FinancialEntryType.BuyIn
                    or FinancialEntryType.Return
                    or FinancialEntryType.Expense
                    or FinancialEntryType.Adjustment))
                    throw new ReversalValidationException("Only financial entries can be reversed.");
                if (await db.FinancialReversals.AnyAsync(
                    reversal => reversal.GameId == gameId
                        && reversal.OriginalEntryId == original.Id,
                    token))
                    throw new ReversalValidationException("The entry has already been reversed.");

                var originalsToReverse = new List<FinancialEntryEntity> { original };
                if (original.EntryType == FinancialEntryType.Return)
                {
                    var linkedAdjustmentIds = await db.ReturnAdjustmentLinks
                        .Where(link => link.GameId == gameId && link.ReturnEntryId == original.Id)
                        .Select(link => link.AdjustmentEntryId)
                        .ToArrayAsync(token);
                    if (linkedAdjustmentIds.Length != 0)
                    {
                        var linked = await db.FinancialEntries
                            .Where(entry => entry.GameId == gameId
                                && linkedAdjustmentIds.Contains(entry.Id)
                                && entry.EntryType == FinancialEntryType.Adjustment)
                            .ToArrayAsync(token);
                        var linkedIds = linked.Select(entry => entry.Id).ToHashSet();
                        var alreadyReversed = await db.FinancialReversals
                            .Where(reversal => reversal.GameId == gameId
                                && linkedIds.Contains(reversal.OriginalEntryId))
                            .Select(reversal => reversal.OriginalEntryId)
                            .ToArrayAsync(token);
                        originalsToReverse.AddRange(
                            linked.Where(entry => !alreadyReversed.Contains(entry.Id)));
                    }
                }

                if (original.EntryType is FinancialEntryType.Return or FinancialEntryType.Adjustment)
                {
                    var targetIds = originalsToReverse.Select(entry => entry.Id).ToArray();
                    var remaining = await db.FinancialEntries.AsNoTracking()
                        .Where(entry => entry.GameId == gameId
                            && entry.ParticipantId == original.ParticipantId
                            && (entry.EntryType == FinancialEntryType.Return
                                || entry.EntryType == FinancialEntryType.Adjustment)
                            && !targetIds.Contains(entry.Id)
                            && !db.FinancialReversals.Any(reversal =>
                                reversal.GameId == gameId && reversal.OriginalEntryId == entry.Id))
                        .SumAsync(entry => (decimal)entry.PointQuantity, token);
                    if (remaining < 0)
                        throw new ReversalValidationException(
                            "Reverse the relevant negative adjustment first; this reversal would make adjusted returns negative.");
                }

                var reversalIds = new List<Guid>();
                foreach (var target in originalsToReverse)
                {
                    var marker = new FinancialEntryEntity
                    {
                        Id = Guid.NewGuid(),
                        GameId = gameId,
                        ParticipantId = target.ParticipantId,
                        EntryType = FinancialEntryType.Reversal,
                        MinorUnitAmount = 0,
                        PointQuantity = 0,
                        ActorAccountId = accountId,
                        RecordedAt = DateTimeOffset.UtcNow,
                        CorrelationId = correlation,
                    };
                    db.FinancialEntries.Add(marker);
                    db.FinancialReversals.Add(new FinancialReversalEntity
                    {
                        GameId = gameId,
                        ParticipantId = target.ParticipantId,
                        OriginalEntryId = target.Id,
                        OriginalEntryType = target.EntryType,
                        ReversalEntryId = marker.Id,
                        ReversalEntryType = FinancialEntryType.Reversal,
                        Reason = request.Reason.Trim(),
                    });
                    reversalIds.Add(marker.Id);
                }

                var draftProposals = await db.SettlementProposals
                    .Where(proposal => proposal.GameId == gameId
                        && proposal.Status == SettlementProposalStatus.Draft)
                    .ToArrayAsync(token);
                foreach (var proposal in draftProposals)
                    proposal.Status = SettlementProposalStatus.Cancelled;

                return new ReversalReceipt(
                    original.Id,
                    reversalIds,
                    request.Reason.Trim(),
                    version);
            },
            cancellationToken);
    }
}
