using Poker.Application.Authorization;
using Poker.Domain.Financial;

namespace Poker.Application.Games;

public sealed record ParticipantPlanRequest(
    ParticipantTransition Operation,
    Guid? ParticipantId,
    Guid? ProfileId,
    long ExpectedVersion,
    string? Reason);

public interface IParticipantPlanning
{
    Task<GameResult<ParticipantTransitionPlan>> PlanAsync(
        ActorIdentity actor,
        Guid groupId,
        Guid gameId,
        ParticipantPlanRequest request,
        CancellationToken cancellationToken);
}
