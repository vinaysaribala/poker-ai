namespace Poker.Domain.Financial;

public readonly record struct ExpenseParticipantOrder(Guid ParticipantId, int OriginalJoinOrder);

public readonly record struct ExpenseShare(Guid ParticipantId, long MinorUnits);

public static class ExpenseAllocation
{
    public static IReadOnlyList<ExpenseShare> Allocate(
        long totalMinorUnits,
        Guid payerParticipantId,
        IReadOnlyList<Guid>? selectedContributorIds,
        IReadOnlyList<ExpenseParticipantOrder> participantOrder)
    {
        ArgumentNullException.ThrowIfNull(participantOrder);
        if (totalMinorUnits <= 0)
            throw new ExpenseValidationException("Expense amount must be positive.");

        var contributors = ExpenseRules.NormalizeContributorIds(
            payerParticipantId,
            selectedContributorIds);
        if (participantOrder.Any(item => item.ParticipantId == Guid.Empty || item.OriginalJoinOrder <= 0)
            || participantOrder.Select(item => item.ParticipantId).Distinct().Count() != participantOrder.Count
            || participantOrder.Select(item => item.OriginalJoinOrder).Distinct().Count() != participantOrder.Count)
        {
            throw new ExpenseValidationException("Participants require unique identities and original joining order.");
        }

        var selected = contributors.ToHashSet();
        var orderedContributors = participantOrder
            .Where(item => selected.Contains(item.ParticipantId))
            .OrderBy(item => item.OriginalJoinOrder)
            .ToArray();
        if (orderedContributors.Length != selected.Count)
            throw new ExpenseValidationException("Every expense contributor must belong to the game.");

        var share = totalMinorUnits / orderedContributors.Length;
        var remainder = totalMinorUnits % orderedContributors.Length;
        return Array.AsReadOnly(orderedContributors
            .Select((participant, index) => new ExpenseShare(
                participant.ParticipantId,
                share + (index < remainder ? 1 : 0)))
            .ToArray());
    }
}
