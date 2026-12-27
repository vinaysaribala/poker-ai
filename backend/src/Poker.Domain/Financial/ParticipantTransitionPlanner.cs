namespace Poker.Domain.Financial;

public enum ParticipantTransition
{
    LateJoin = 1,
    EarlyDeparture = 2,
    TemporaryAbsence = 3,
    Removal = 4,
    Rejoin = 5,
}

public enum PlanningParticipantState
{
    Unknown = 0,
    Active = 1,
    Away = 2,
    Removed = 3,
}

public enum PlanningEntryType
{
    BuyIn,
    Return,
    Expense,
    Adjustment,
}

public enum PlanningReturnPurpose
{
    EarlyDeparture,
    Other,
}

public enum PlanningAdjustmentLinkage
{
    Independent,
    ReturnLinked,
}

public sealed record PlanningEntry(
    Guid Id,
    Guid ParticipantId,
    PlanningEntryType Type,
    long Points,
    decimal MinorUnitAmount,
    PlanningReturnPurpose? ReturnPurpose,
    PlanningAdjustmentLinkage? AdjustmentLinkage,
    bool Reversed,
    IReadOnlyList<Guid> LinkedReturnIds,
    IReadOnlyList<Guid> ContributorIds);

public sealed record PlanningDraft(Guid Id, IReadOnlyList<Guid> InstructionIds);

public sealed record ExpenseRedistribution(
    Guid ExpenseId,
    Guid PayerParticipantId,
    decimal MinorUnitAmount,
    IReadOnlyList<Guid> RemainingContributorIds);

public sealed record ParticipantTransitionPlan(
    ParticipantTransition Operation,
    long GameVersion,
    Guid? ParticipantId,
    Guid? ProfileId,
    string? Reason,
    bool RequiresReturn,
    bool RequiresFreshReturn,
    bool InvalidatesPreview,
    long RestoredPoints,
    IReadOnlyList<Guid> EntriesToReverse,
    IReadOnlyList<Guid> PaidExpensesToReverse,
    IReadOnlyList<ExpenseRedistribution> ExpensesToRedistribute,
    IReadOnlyList<Guid> PreservedAdjustmentIds,
    IReadOnlyList<Guid> DraftProposalIdsToCancel,
    IReadOnlyList<Guid> InstructionIdsToCancel);

public sealed class ParticipantPlanningException(string message) : Exception(message);

public static class ParticipantTransitionPlanner
{
    public static ParticipantTransitionPlan Create(
        ParticipantTransition operation,
        long gameVersion,
        Guid? participantId,
        Guid? profileId,
        string? reason,
        PlanningParticipantState state,
        IReadOnlyList<PlanningEntry> entries,
        IReadOnlyList<PlanningDraft> drafts)
    {
        if (!Enum.IsDefined(operation) || gameVersion <= 0)
            throw new ParticipantPlanningException("Invalid transition or game version.");
        if (reason?.Trim().Length > 500
            || operation is ParticipantTransition.Removal or ParticipantTransition.Rejoin
                && string.IsNullOrWhiteSpace(reason))
            throw new ParticipantPlanningException("A reason of at most 500 characters is required.");
        if (operation == ParticipantTransition.LateJoin)
        {
            if (profileId is null || profileId == Guid.Empty || participantId is not null)
                throw new ParticipantPlanningException("A new group profile is required for a late join.");
        }
        else if (participantId is null || participantId == Guid.Empty || profileId is not null)
            throw new ParticipantPlanningException("A participant is required for this transition.");

        if (operation != ParticipantTransition.LateJoin)
        {
            if (state == PlanningParticipantState.Unknown)
                throw new ParticipantPlanningException("Participant lifecycle provenance is unavailable.");
            var allowed = operation switch
            {
                ParticipantTransition.EarlyDeparture or ParticipantTransition.TemporaryAbsence =>
                    state == PlanningParticipantState.Active,
                ParticipantTransition.Removal =>
                    state is PlanningParticipantState.Active or PlanningParticipantState.Away,
                ParticipantTransition.Rejoin => state == PlanningParticipantState.Away,
                _ => false,
            };
            if (!allowed)
                throw new ParticipantPlanningException("The transition is not available in the participant's current state.");
        }

        var active = entries.Where(entry => !entry.Reversed).ToArray();
        var ownEntries = active.Where(entry => entry.ParticipantId == participantId).ToArray();
        var reversals = new HashSet<Guid>();
        var paidExpenses = new HashSet<Guid>();
        var redistributions = new List<ExpenseRedistribution>();
        var preservedAdjustments = new HashSet<Guid>();
        long restoredPoints = 0;

        if (operation is ParticipantTransition.Rejoin or ParticipantTransition.Removal)
        {
            var ownReturns = ownEntries.Where(entry => entry.Type == PlanningEntryType.Return).ToArray();
            var ownReturnIds = ownReturns.Select(entry => entry.Id).ToHashSet();
            var adjustments = active.Where(entry => entry.Type == PlanningEntryType.Adjustment).ToArray();
            if (ownReturnIds.Count > 0)
            {
                foreach (var adjustment in adjustments)
                {
                    if (adjustment.AdjustmentLinkage is null
                        || adjustment.AdjustmentLinkage == PlanningAdjustmentLinkage.Independent
                            && adjustment.LinkedReturnIds.Count != 0
                        || adjustment.AdjustmentLinkage == PlanningAdjustmentLinkage.ReturnLinked
                            && (adjustment.LinkedReturnIds.Count != 1
                                || !active.Any(entry => entry.Type == PlanningEntryType.Return
                                    && entry.Id == adjustment.LinkedReturnIds[0])))
                        throw new ParticipantPlanningException("Adjustment linkage provenance is unavailable or inconsistent.");
                }
            }

            if (operation == ParticipantTransition.Rejoin)
            {
                if (ownReturns.Length == 0
                    || ownReturns.Any(entry => entry.ReturnPurpose != PlanningReturnPurpose.EarlyDeparture))
                    throw new ParticipantPlanningException("Early-return provenance is unavailable or inconsistent.");
                try
                {
                    foreach (var entry in ownReturns)
                    {
                        if (entry.Points < 0)
                            throw new ParticipantPlanningException("Invalid returned points.");
                        restoredPoints = checked(restoredPoints + entry.Points);
                        reversals.Add(entry.Id);
                    }
                }
                catch (OverflowException)
                {
                    throw new ParticipantPlanningException("Returned points exceed the supported range.");
                }
                if (restoredPoints > ReturnRules.MaxReturnedPoints)
                    throw new ParticipantPlanningException("Returned points exceed the supported range.");

                foreach (var adjustment in adjustments)
                {
                    if (adjustment.LinkedReturnIds.Any(ownReturnIds.Contains))
                        reversals.Add(adjustment.Id);
                    else
                        preservedAdjustments.Add(adjustment.Id);
                }
            }
            else
            {
                if (adjustments.Any(entry => entry.ParticipantId != participantId
                    && entry.LinkedReturnIds.Any(ownReturnIds.Contains)))
                    throw new ParticipantPlanningException("Cross-participant linked adjustments require reconciliation.");

                foreach (var entry in ownEntries)
                {
                    if (entry.Type == PlanningEntryType.Expense
                        && !entry.ContributorIds.Contains(entry.ParticipantId))
                        throw new ParticipantPlanningException("Expense contributor provenance is inconsistent.");
                    reversals.Add(entry.Id);
                    if (entry.Type == PlanningEntryType.Expense)
                        paidExpenses.Add(entry.Id);
                }
                foreach (var expense in active.Where(entry =>
                    entry.Type == PlanningEntryType.Expense
                    && entry.ParticipantId != participantId
                    && entry.ContributorIds.Contains(participantId!.Value)))
                {
                    var remaining = expense.ContributorIds.Where(id => id != participantId).ToArray();
                    if (remaining.Length == 0 || !remaining.Contains(expense.ParticipantId))
                        throw new ParticipantPlanningException("Expense contributor provenance is inconsistent.");
                    redistributions.Add(new ExpenseRedistribution(
                        expense.Id, expense.ParticipantId, expense.MinorUnitAmount, remaining));
                }
                foreach (var adjustment in adjustments.Where(entry => !reversals.Contains(entry.Id)))
                    preservedAdjustments.Add(adjustment.Id);
            }
        }

        var resetsInstructions = operation is ParticipantTransition.Rejoin or ParticipantTransition.Removal;
        return new ParticipantTransitionPlan(
            operation, gameVersion, participantId, profileId, reason?.Trim(),
            operation is ParticipantTransition.EarlyDeparture or ParticipantTransition.TemporaryAbsence,
            operation == ParticipantTransition.Rejoin,
            true,
            restoredPoints,
            reversals.Order().ToArray(),
            paidExpenses.Order().ToArray(),
            redistributions.OrderBy(item => item.ExpenseId).ToArray(),
            preservedAdjustments.Order().ToArray(),
            resetsInstructions ? drafts.Select(draft => draft.Id).Order().ToArray() : [],
            resetsInstructions ? drafts.SelectMany(draft => draft.InstructionIds).Distinct().Order().ToArray() : []);
    }
}
