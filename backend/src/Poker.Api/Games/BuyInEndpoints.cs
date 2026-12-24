using Microsoft.AspNetCore.Mvc;
using Poker.Application.Authorization;
using Poker.Application.Financial;
using Poker.Application.Games;
using Poker.Domain.Financial;

namespace Poker.Api.Games;

public static class BuyInEndpoints
{
    public static void MapBuyIns(this RouteGroupBuilder groups)
    {
        var routes = groups.MapGroup("/{groupId:guid}/games/{gameId:guid}/buy-ins");
        routes.AddEndpointFilter(async (context, next) =>
        {
            context.HttpContext.Response.Headers.CacheControl = "no-store";
            try
            {
                return await next(context);
            }
            catch (BuyInValidationException error)
            {
                return TypedResults.ValidationProblem(new Dictionary<string, string[]> { ["buyIn"] = [error.Message] });
            }
        });

        routes.MapGet("", async Task<IResult> (Guid groupId, Guid gameId, HttpContext context,
            IBuyIns service, CancellationToken ct) =>
        {
            var actor = ActorIdentityResolver.Resolve(context.User);
            if (actor is null) return TypedResults.Unauthorized();
            var ledger = await service.ReadAsync(actor, groupId, gameId, ct);
            return ledger is null ? TypedResults.NotFound() : TypedResults.Ok(ledger);
        }).WithName("ReadGameBuyIns").Produces<BuyInLedger>().Produces(401).Produces(404);

        routes.MapPut("/settings", async Task<IResult> (Guid groupId, Guid gameId, BuyInSettings settings,
            HttpContext context, IBuyIns service, CancellationToken ct) =>
        {
            var actor = ActorIdentityResolver.Resolve(context.User);
            if (actor is null) return TypedResults.Unauthorized();
            var result = await service.ConfigureAsync(actor, groupId, gameId, settings, Correlation(context), ct);
            return result.Status switch
            {
                GameCommandStatus.Succeeded => TypedResults.Ok(result.Value!),
                GameCommandStatus.NotFound => TypedResults.NotFound(),
                GameCommandStatus.Forbidden => TypedResults.Forbid(),
                _ => TypedResults.Conflict(),
            };
        }).WithName("ConfigureGameBuyIns").Produces<GameView>().ProducesValidationProblem()
            .Produces(401).Produces(403).Produces(404).Produces(409);

        routes.MapPost("", async Task<IResult> (Guid groupId, Guid gameId, BuyInRequest request,
            [FromHeader(Name = "Idempotency-Key")] string key, HttpContext context, IBuyIns service, CancellationToken ct) =>
        {
            var actor = ActorIdentityResolver.Resolve(context.User);
            if (actor is null) return TypedResults.Unauthorized();
            var result = await service.RecordAsync(actor, groupId, gameId, request, key, Correlation(context), ct);
            return result.Status switch
            {
                FinancialCommandStatus.Succeeded => TypedResults.Ok(result.Value!),
                FinancialCommandStatus.NotFound => TypedResults.NotFound(),
                FinancialCommandStatus.Forbidden => TypedResults.Forbid(),
                _ => TypedResults.Conflict(),
            };
        }).WithName("RecordGameBuyIn").Produces<BuyInReceipt>().ProducesValidationProblem()
            .Produces(401).Produces(403).Produces(404).Produces(409);
    }

    private static string Correlation(HttpContext context)
    {
        var value = context.Response.Headers["X-Correlation-ID"].ToString();
        return string.IsNullOrWhiteSpace(value) || value.Length > 128 ? context.TraceIdentifier : value;
    }
}
