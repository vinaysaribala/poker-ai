using Microsoft.AspNetCore.Mvc;
using Poker.Application.Authorization;
using Poker.Application.Financial;
using Poker.Domain.Financial;

namespace Poker.Api.Games;

public static class ExpenseEndpoints
{
    public static void MapExpenses(this RouteGroupBuilder groups)
    {
        var routes = groups.MapGroup("/{groupId:guid}/games/{gameId:guid}/expenses");
        routes.AddEndpointFilter(async (context, next) =>
        {
            context.HttpContext.Response.Headers.CacheControl = "no-store";
            try
            {
                return await next(context);
            }
            catch (ExpenseValidationException error)
            {
                return TypedResults.ValidationProblem(new Dictionary<string, string[]>
                {
                    ["expense"] = [error.Message],
                });
            }
        });

        routes.MapGet("", async Task<IResult> (
            Guid groupId,
            Guid gameId,
            HttpContext context,
            IExpenses service,
            CancellationToken cancellationToken) =>
        {
            var actor = ActorIdentityResolver.Resolve(context.User);
            if (actor is null)
                return TypedResults.Unauthorized();
            var ledger = await service.ReadExpensesAsync(actor, groupId, gameId, cancellationToken);
            return ledger is null ? TypedResults.NotFound() : TypedResults.Ok(ledger);
        })
        .WithName("ReadGameExpenses")
        .Produces<ExpenseLedger>()
        .Produces(401)
        .Produces(404);

        routes.MapPost("", async Task<IResult> (
            Guid groupId,
            Guid gameId,
            ExpenseRequest request,
            [FromHeader(Name = "Idempotency-Key")] string key,
            HttpContext context,
            IExpenses service,
            CancellationToken cancellationToken) =>
        {
            var actor = ActorIdentityResolver.Resolve(context.User);
            if (actor is null)
                return TypedResults.Unauthorized();
            var correlation = context.Response.Headers["X-Correlation-ID"].ToString();
            if (string.IsNullOrWhiteSpace(correlation) || correlation.Length > 128)
                correlation = context.TraceIdentifier;

            var result = await service.RecordExpenseAsync(
                actor,
                groupId,
                gameId,
                request,
                key,
                correlation,
                cancellationToken);
            return result.Status switch
            {
                FinancialCommandStatus.Succeeded => TypedResults.Ok(result.Value!),
                FinancialCommandStatus.NotFound => TypedResults.NotFound(),
                FinancialCommandStatus.Forbidden => TypedResults.Forbid(),
                _ => TypedResults.Conflict(),
            };
        })
        .WithName("RecordGameExpense")
        .Produces<ExpenseReceipt>()
        .ProducesValidationProblem()
        .Produces(401)
        .Produces(403)
        .Produces(404)
        .Produces(409);

        routes.MapPut("/defaults", async Task<IResult> (
            Guid groupId,
            Guid gameId,
            ExpenseDefaultsRequest request,
            [FromHeader(Name = "Idempotency-Key")] string key,
            HttpContext context,
            IExpenses service,
            CancellationToken cancellationToken) =>
        {
            var actor = ActorIdentityResolver.Resolve(context.User);
            if (actor is null)
                return TypedResults.Unauthorized();
            var correlation = context.Response.Headers["X-Correlation-ID"].ToString();
            if (string.IsNullOrWhiteSpace(correlation) || correlation.Length > 128)
                correlation = context.TraceIdentifier;

            var result = await service.UpdateDefaultContributorsAsync(
                actor,
                groupId,
                gameId,
                request,
                key,
                correlation,
                cancellationToken);
            return result.Status switch
            {
                FinancialCommandStatus.Succeeded => TypedResults.Ok(result.Value!),
                FinancialCommandStatus.NotFound => TypedResults.NotFound(),
                FinancialCommandStatus.Forbidden => TypedResults.Forbid(),
                _ => TypedResults.Conflict(),
            };
        })
        .WithName("UpdateGameExpenseDefaults")
        .Produces<ExpenseDefaultsReceipt>()
        .ProducesValidationProblem()
        .Produces(401)
        .Produces(403)
        .Produces(404)
        .Produces(409);
    }
}
