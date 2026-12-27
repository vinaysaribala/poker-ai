using Poker.Application.Authorization;
using Poker.Application.Games;
using Poker.Domain.Financial;

namespace Poker.Api.Games;

public static class ParticipantPlanEndpoints
{
    public static void MapParticipantPlans(this RouteGroupBuilder groups)
    {
        groups.MapPost("/{groupId:guid}/games/{gameId:guid}/participant-transition-plans",
            async Task<IResult> (
                Guid groupId, Guid gameId, ParticipantPlanRequest request,
                HttpContext context, IParticipantPlanning service, CancellationToken cancellationToken) =>
            {
                context.Response.Headers.CacheControl = "no-store";
                var actor = ActorIdentityResolver.Resolve(context.User);
                if (actor is null)
                    return TypedResults.Unauthorized();
                var result = await service.PlanAsync(actor, groupId, gameId, request, cancellationToken);
                return result.Status switch
                {
                    GameCommandStatus.Succeeded when result.Value is not null => TypedResults.Ok(result.Value),
                    GameCommandStatus.Invalid when result.Errors is not null =>
                        TypedResults.ValidationProblem(result.Errors.ToDictionary(item => item.Key, item => item.Value)),
                    GameCommandStatus.NotFound => TypedResults.NotFound(),
                    GameCommandStatus.Forbidden => TypedResults.Forbid(),
                    GameCommandStatus.Conflict => TypedResults.Conflict(),
                    _ => throw new InvalidOperationException("Invalid participant planning result."),
                };
            })
            .WithName("PlanParticipantTransition")
            .WithSummary("Preview a participant transition without applying it")
            .Produces<ParticipantTransitionPlan>()
            .ProducesValidationProblem()
            .Produces(401)
            .Produces(403)
            .Produces(404)
            .Produces(409);
    }
}
