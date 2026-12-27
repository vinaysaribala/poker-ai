using Poker.Domain.Financial;

namespace Poker.Api.IntegrationTests;

public sealed class ParticipantTransitionPlannerTests
{
    private readonly Guid _payer = Guid.NewGuid();
    private readonly Guid _other = Guid.NewGuid();
    private readonly Guid _third = Guid.NewGuid();

    [Fact]
    public void RemovalIdentifiesPaidExpensesAndNonpayerRedistribution()
    {
        var paid = Entry(_payer, PlanningEntryType.Expense) with
        {
            MinorUnitAmount = 100,
            ContributorIds = [_payer, _other, _third],
        };
        var otherPaid = Entry(_other, PlanningEntryType.Expense) with
        {
            MinorUnitAmount = 100,
            ContributorIds = [_payer, _other, _third],
        };
        var buyIn = Entry(_payer, PlanningEntryType.BuyIn);
        var reversed = Entry(_payer, PlanningEntryType.BuyIn) with { Reversed = true };
        var proposal = Guid.NewGuid();
        var instruction = Guid.NewGuid();
        var plan = ParticipantTransitionPlanner.Create(
            ParticipantTransition.Removal, 7, _payer, null, "Synthetic reason", PlanningParticipantState.Active,
            [paid, otherPaid, buyIn, reversed], [new PlanningDraft(proposal, [instruction])]);

        Assert.Equal(new[] { buyIn.Id, paid.Id }.Order(), plan.EntriesToReverse);
        Assert.Equal([paid.Id], plan.PaidExpensesToReverse);
        var redistribution = Assert.Single(plan.ExpensesToRedistribute);
        Assert.Equal(otherPaid.Id, redistribution.ExpenseId);
        Assert.Equal(100m, redistribution.MinorUnitAmount);
        Assert.Equal([_other, _third], redistribution.RemainingContributorIds);
        Assert.Equal([proposal], plan.DraftProposalIdsToCancel);
        Assert.Equal([instruction], plan.InstructionIdsToCancel);
        Assert.DoesNotContain(reversed.Id, plan.EntriesToReverse);
    }

    [Fact]
    public void RejoinPlansReturnAndLinkedAdjustmentButPreservesIndependentAdjustment()
    {
        var returned = Entry(_payer, PlanningEntryType.Return) with
        {
            Points = 350,
            ReturnPurpose = PlanningReturnPurpose.EarlyDeparture,
        };
        var linked = Entry(_payer, PlanningEntryType.Adjustment) with
        {
            AdjustmentLinkage = PlanningAdjustmentLinkage.ReturnLinked,
            LinkedReturnIds = [returned.Id],
        };
        var independent = Entry(_other, PlanningEntryType.Adjustment) with
        {
            AdjustmentLinkage = PlanningAdjustmentLinkage.Independent,
        };
        var proposal = Guid.NewGuid();
        var thirdPartyInstruction = Guid.NewGuid();
        var plan = ParticipantTransitionPlanner.Create(
            ParticipantTransition.Rejoin, 9, _payer, null, "Synthetic reason", PlanningParticipantState.Away,
            [returned, linked, independent], [new PlanningDraft(proposal, [thirdPartyInstruction])]);

        Assert.Equal(350, plan.RestoredPoints);
        Assert.Equal(new[] { returned.Id, linked.Id }.Order(), plan.EntriesToReverse);
        Assert.Equal([independent.Id], plan.PreservedAdjustmentIds);
        Assert.Equal([thirdPartyInstruction], plan.InstructionIdsToCancel);
        Assert.Empty(plan.ExpensesToRedistribute);
        Assert.True(plan.RequiresFreshReturn);
    }

    [Fact]
    public void RejoinRejectsUnknownReturnOrAdjustmentProvenance()
    {
        var returned = Entry(_payer, PlanningEntryType.Return) with
        {
            Points = 350,
            ReturnPurpose = PlanningReturnPurpose.EarlyDeparture,
        };
        var unknownAdjustment = Entry(_other, PlanningEntryType.Adjustment);
        Assert.Throws<ParticipantPlanningException>(() => ParticipantTransitionPlanner.Create(
            ParticipantTransition.Rejoin, 1, _payer, null, "Synthetic reason", PlanningParticipantState.Away,
            [returned, unknownAdjustment], []));
        Assert.Throws<ParticipantPlanningException>(() => ParticipantTransitionPlanner.Create(
            ParticipantTransition.Rejoin, 1, _payer, null, "Synthetic reason", PlanningParticipantState.Away,
            [returned with { ReturnPurpose = null }], []));
        Assert.Throws<ParticipantPlanningException>(() => ParticipantTransitionPlanner.Create(
            ParticipantTransition.Rejoin, 1, _payer, null, "Synthetic reason", PlanningParticipantState.Unknown,
            [returned], []));
    }

    [Theory]
    [InlineData(ParticipantTransition.EarlyDeparture)]
    [InlineData(ParticipantTransition.TemporaryAbsence)]
    public void EarlyDepartureDoesNotPlanRemovalOrCancelInstructions(ParticipantTransition operation)
    {
        var proposal = Guid.NewGuid();
        var instruction = Guid.NewGuid();
        var plan = ParticipantTransitionPlanner.Create(
            operation, 2, _payer, null, null, PlanningParticipantState.Active,
            [Entry(_payer, PlanningEntryType.BuyIn)], [new PlanningDraft(proposal, [instruction])]);

        Assert.True(plan.RequiresReturn);
        Assert.True(plan.InvalidatesPreview);
        Assert.Empty(plan.EntriesToReverse);
        Assert.Empty(plan.ExpensesToRedistribute);
        Assert.Empty(plan.InstructionIdsToCancel);
    }

    [Fact]
    public void LateJoinPlansNoReversalsAndRemovalRequiresReason()
    {
        var plan = ParticipantTransitionPlanner.Create(
            ParticipantTransition.LateJoin, 3, null, _third, null, PlanningParticipantState.Unknown,
            [Entry(_payer, PlanningEntryType.BuyIn)], []);
        Assert.Equal(_third, plan.ProfileId);
        Assert.True(plan.InvalidatesPreview);
        Assert.Empty(plan.EntriesToReverse);
        Assert.Throws<ParticipantPlanningException>(() => ParticipantTransitionPlanner.Create(
            ParticipantTransition.Removal, 3, _payer, null, " ", PlanningParticipantState.Active, [], []));
    }

    private static PlanningEntry Entry(Guid participantId, PlanningEntryType type) =>
        new(Guid.NewGuid(), participantId, type, 0, 0, null, null, false, [], []);
}
