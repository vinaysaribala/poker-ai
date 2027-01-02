using Microsoft.AspNetCore.Mvc;
using Poker.Application.Authorization;
using Poker.Application.Financial;
using Poker.Domain.Financial;

namespace Poker.Api.Games;

public static class ReversalEndpoints
{
    public static void MapReversals(this RouteGroupBuilder groups)
    {
        var routes = groups.MapGroup("/{groupId:guid}/games/{gameId:guid}/reversals");
        routes.AddEndpointFilter(async (context, next) =>
        {
            context.HttpContext.Response.Headers.CacheControl = "no-store";
            try
            {
                return await next(context);
            }
            catch (ReversalValidationException error)
            {
                return TypedResults.ValidationProblem(new Dictionary<string, string[]>
                {
                    ["reversals"] = [error.Message],
                });
            }
        });

        routes.MapGet("", async Task<IResult> (
            Guid groupId,
            Guid gameId,
            HttpContext context,
            IReversals service,
            CancellationToken cancellationToken) =>
        {
            var actor = ActorIdentityResolver.Resolve(context.User);
            if (actor is null)
                return TypedResults.Unauthorized();
            var ledger = await service.ReadReversalsAsync(actor, groupId, gameId, cancellationToken);
            return ledger is null ? TypedResults.NotFound() : TypedResults.Ok(ledger);
        })
        .WithName("ReadGameReversals")
        .Produces<ReversalLedger>()
        .Produces(401)
        .Produces(404);

        routes.MapPost("", async Task<IResult> (
            Guid groupId,
            Guid gameId,
            ReversalRequest request,
            [FromHeader(Name = "Idempotency-Key")] string key,
            HttpContext context,
            IReversals service,
            CancellationToken cancellationToken) =>
        {
            var actor = ActorIdentityResolver.Resolve(context.User);
            if (actor is null)
                return TypedResults.Unauthorized();
            var correlation = context.Response.Headers["X-Correlation-ID"].ToString();
            if (string.IsNullOrWhiteSpace(correlation) || correlation.Length > 128)
                correlation = context.TraceIdentifier;
            var result = await service.ReverseAsync(
                actor, groupId, gameId, request, key, correlation, cancellationToken);
            return result.Status switch
            {
                FinancialCommandStatus.Succeeded => TypedResults.Ok(result.Value!),
                FinancialCommandStatus.NotFound => TypedResults.NotFound(),
                FinancialCommandStatus.Forbidden => TypedResults.Forbid(),
                FinancialCommandStatus.StaleUncommitted => TypedResults.Problem(
                    statusCode: StatusCodes.Status409Conflict,
                    type: "urn:poker-ai:reversal:stale-uncommitted",
                    title: "The reversal was not recorded and its game version is outdated."),
                _ => TypedResults.Conflict(),
            };
        })
        .WithName("ReverseFinancialEntry")
        .Produces<ReversalReceipt>()
        .ProducesValidationProblem()
        .Produces(401)
        .Produces(403)
        .Produces(404)
        .Produces(409);
    }
}
