using System.Data;
using Microsoft.EntityFrameworkCore;
using Poker.Application.Authorization;
using Poker.Application.Games;
using Poker.Domain.Authorization;
using Poker.Domain.Financial;
using Poker.Infrastructure.Persistence.Entities;

namespace Poker.Infrastructure.Persistence;

public sealed partial class GameStore : IParticipantPlanning
{
    public async Task<GameResult<ParticipantTransitionPlan>> PlanAsync(
        ActorIdentity actor,
        Guid groupId,
        Guid gameId,
        ParticipantPlanRequest request,
        CancellationToken cancellationToken)
    {
        if (!Enum.IsDefined(request.Operation) || request.ExpectedVersion <= 0)
            return Invalid("Select a transition and provide the current game version.");

        await using var transaction = await db.Database.BeginTransactionAsync(
            IsolationLevel.ReadCommitted, cancellationToken);
        var (group, account, membership) = await LockAccessAsync(actor, groupId, cancellationToken);
        if (group is null || account is null || membership is null)
            return new(GameCommandStatus.NotFound);

        bool Allowed(GroupOperation operation) => GroupAuthorizationPolicy.Evaluate(
            membership.Role, operation, group.PlayerEntryMode, membership.OrganizerPermissions,
            true, group.IsArchived) == GroupAccessDecision.Allowed;

        var operation = request.Operation is ParticipantTransition.EarlyDeparture or ParticipantTransition.TemporaryAbsence
            ? GroupOperation.RecordBuyInsAndReturns
            : GroupOperation.AddPlayersToGames;
        if (!Allowed(GroupOperation.ReadGroupData) || !Allowed(operation)
            || request.Operation is ParticipantTransition.Rejoin or ParticipantTransition.Removal
                && !Allowed(GroupOperation.ReverseTransactions))
            return new(GameCommandStatus.Forbidden);

        var game = await db.Games.AsNoTracking().SingleOrDefaultAsync(
            item => item.Id == gameId && item.GroupId == groupId, cancellationToken);
        if (game is null)
            return new(GameCommandStatus.NotFound);
        if (game.State != GameState.Active || game.RowVersion != request.ExpectedVersion)
            return new(GameCommandStatus.Conflict);

        var participants = await db.GameParticipants.AsNoTracking()
            .Where(item => item.GameId == gameId)
            .OrderBy(item => item.JoinOrder)
            .ToArrayAsync(cancellationToken);
        var target = participants.SingleOrDefault(item => item.Id == request.ParticipantId);
        if (request.Operation == ParticipantTransition.LateJoin)
        {
            if (request.ProfileId is null || request.ParticipantId is not null
                || !await db.Profiles.AsNoTracking().AnyAsync(
                    profile => profile.Id == request.ProfileId && profile.GroupId == groupId, cancellationToken)
                || participants.Any(item => item.ProfileId == request.ProfileId))
                return Invalid("Select a new profile in this group.");
        }
        else if (target is null || request.ProfileId is not null)
            return Invalid("Select a participant in this game.");

        var reversals = await db.FinancialReversals.AsNoTracking()
            .Where(entry => entry.GameId == gameId).ToArrayAsync(cancellationToken);
        var entries = await db.FinancialEntries.AsNoTracking()
            .Where(entry => entry.GameId == gameId).ToArrayAsync(cancellationToken);
        var orphanMarkers = entries
            .Where(entry => entry.EntryType == FinancialEntryType.Reversal)
            .Select(entry => entry.Id)
            .Except(reversals.Select(reversal => reversal.ReversalEntryId))
            .ToArray();
        if (orphanMarkers.Length != 0)
            return Invalid("Reversal history contains an orphan reversal marker.");
        foreach (var reversal in reversals)
        {
            var original = await db.FinancialEntries.AsNoTracking().SingleOrDefaultAsync(
                entry => entry.Id == reversal.OriginalEntryId
                    && entry.GameId == reversal.GameId
                    && entry.ParticipantId == reversal.ParticipantId
                    && entry.EntryType == reversal.OriginalEntryType,
                cancellationToken);
            var marker = await db.FinancialEntries.AsNoTracking().SingleOrDefaultAsync(
                entry => entry.Id == reversal.ReversalEntryId
                    && entry.GameId == reversal.GameId
                    && entry.ParticipantId == reversal.ParticipantId
                    && entry.EntryType == FinancialEntryType.Reversal,
                cancellationToken);
            if (original is null || marker is null)
                return Invalid("Reversal history contains an incomplete original or marker.");
        }
        var reversedIds = reversals.Select(reversal => reversal.OriginalEntryId).ToHashSet();
        var links = await db.ReturnAdjustmentLinks.AsNoTracking()
            .Where(link => link.GameId == gameId).ToArrayAsync(cancellationToken);
        var contributors = await db.ExpenseContributors.AsNoTracking()
            .Where(item => item.GameId == gameId).ToArrayAsync(cancellationToken);
        var joinOrder = participants.ToDictionary(item => item.Id, item => item.JoinOrder);
        var input = new List<PlanningEntry>();
        foreach (var entry in entries.Where(item => item.EntryType != FinancialEntryType.Reversal))
        {
            var type = entry.EntryType switch
            {
                FinancialEntryType.BuyIn => PlanningEntryType.BuyIn,
                FinancialEntryType.Return => PlanningEntryType.Return,
                FinancialEntryType.Expense => PlanningEntryType.Expense,
                FinancialEntryType.Adjustment => PlanningEntryType.Adjustment,
                _ => throw new InvalidOperationException("Unsupported financial entry type."),
            };
            var purpose = entry.ReturnPurpose switch
            {
                ReturnPurpose.EarlyDeparture => PlanningReturnPurpose.EarlyDeparture,
                ReturnPurpose.Other => PlanningReturnPurpose.Other,
                null => (PlanningReturnPurpose?)null,
                _ => throw new InvalidOperationException("Unsupported return purpose."),
            };
            var linkage = entry.AdjustmentLinkage switch
            {
                AdjustmentLinkage.Independent => PlanningAdjustmentLinkage.Independent,
                AdjustmentLinkage.ReturnLinked => PlanningAdjustmentLinkage.ReturnLinked,
                null => (PlanningAdjustmentLinkage?)null,
                _ => throw new InvalidOperationException("Unsupported adjustment linkage."),
            };
            input.Add(new PlanningEntry(
                entry.Id, entry.ParticipantId, type, entry.PointQuantity, entry.MinorUnitAmount,
                purpose, linkage, reversedIds.Contains(entry.Id),
                links.Where(link => link.AdjustmentEntryId == entry.Id)
                    .Select(link => link.ReturnEntryId).Order().ToArray(),
                contributors.Where(item => item.FinancialEntryId == entry.Id)
                    .OrderBy(item => joinOrder[item.ParticipantId])
                    .Select(item => item.ParticipantId).ToArray()));
        }

        var proposals = await db.SettlementProposals.AsNoTracking()
            .Where(item => item.GameId == gameId && item.Status == SettlementProposalStatus.Draft)
            .ToArrayAsync(cancellationToken);
        var instructions = await db.SettlementInstructions.AsNoTracking()
            .Where(item => item.GameId == gameId).ToArrayAsync(cancellationToken);
        var drafts = proposals.Select(item => new PlanningDraft(
            item.Id, instructions.Where(instruction => instruction.ProposalId == item.Id)
                .Select(instruction => instruction.Id).Order().ToArray())).ToArray();
        var state = target?.LifecycleState switch
        {
            ParticipantLifecycleState.Active => PlanningParticipantState.Active,
            ParticipantLifecycleState.Away => PlanningParticipantState.Away,
            ParticipantLifecycleState.Removed => PlanningParticipantState.Removed,
            _ => PlanningParticipantState.Unknown,
        };
        try
        {
            var plan = ParticipantTransitionPlanner.Create(
                request.Operation, game.RowVersion, request.ParticipantId, request.ProfileId,
                request.Reason, state, input, drafts);
            if (input.Any(entry => entry.Type == PlanningEntryType.Adjustment
                    && plan.EntriesToReverse.Contains(entry.Id))
                && !Allowed(GroupOperation.MakeFinancialAdjustments))
                return new(GameCommandStatus.Forbidden);
            if ((plan.PaidExpensesToReverse.Count != 0 || plan.ExpensesToRedistribute.Count != 0)
                && !Allowed(GroupOperation.ManageExpenses))
                return new(GameCommandStatus.Forbidden);
            await transaction.CommitAsync(cancellationToken);
            return new(GameCommandStatus.Succeeded, plan);
        }
        catch (ParticipantPlanningException error)
        {
            return Invalid(error.Message);
        }
    }

    private static GameResult<ParticipantTransitionPlan> Invalid(string message) =>
        new(GameCommandStatus.Invalid, Errors: new Dictionary<string, string[]>
        {
            ["transition"] = [message],
        });
}
