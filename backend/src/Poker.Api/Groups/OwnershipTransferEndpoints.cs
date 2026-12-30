using Poker.Api.Realtime;
using Poker.Application.Authorization;

namespace Poker.Api.Groups;

public static class OwnershipTransferEndpoints
{
    public static void MapOwnershipTransfers(this WebApplication app)
    {
        var routes = app.MapGroup("/api/v1/groups/{groupId:guid}/ownership-transfers")
            .WithTags("Local ownership transfers")
            .RequireAuthorization()
            .RequireRateLimiting("invitations");
        routes.AddEndpointFilter(async (context, next) =>
        {
            context.HttpContext.Response.Headers.CacheControl = "no-store";
            if (ActorIdentityResolver.Resolve(context.HttpContext.User) is null)
                return TypedResults.Unauthorized();
            if (!context.HttpContext.RequestServices.GetRequiredService<LocalOwnershipTransferOptions>().Enabled)
                return TypedResults.Problem(statusCode: 503,
                    title: "Verified account access for ownership transfers has not been validated.");
            return await next(context);
        });

        routes.MapGet("/", async Task<IResult> (
            Guid groupId, HttpContext context, IOwnershipTransfers service, CancellationToken ct) =>
        {
            var result = await service.ListAsync(Actor(context), groupId, ct);
            return result is null ? TypedResults.NotFound() : TypedResults.Ok(result);
        }).WithName("ListOwnershipTransfers").WithSummary("List eligible recipients and visible pending ownership transfers")
            .Produces<OwnershipTransferList>().Produces(401).Produces(404).Produces(429).ProducesProblem(503);

        routes.MapGet("/{transferId:guid}", async Task<IResult> (
            Guid groupId, Guid transferId, HttpContext context, IOwnershipTransfers service, CancellationToken ct) =>
        {
            var result = await service.ListAsync(Actor(context), groupId, ct);
            var transfer = result?.Requests.SingleOrDefault(x => x.Id == transferId);
            return transfer is null ? TypedResults.NotFound() : TypedResults.Ok(transfer);
        }).WithName("GetOwnershipTransfer").WithSummary("Get a visible pending ownership transfer")
            .Produces<OwnershipTransferView>().Produces(401).Produces(404).Produces(429).ProducesProblem(503);

        routes.MapPost("/", async Task<IResult> (
            Guid groupId, CreateOwnershipTransferRequest request, HttpContext context,
            IOwnershipTransfers service, CancellationToken ct) =>
        {
            if (request.RecipientAccountId == Guid.Empty) return TypedResults.BadRequest();
            var result = await service.CreateAsync(
                Actor(context), groupId, request.RecipientAccountId, Correlation(context), ct);
            return result.Status == MembershipCommandStatus.Succeeded && result.Transfer is not null
                ? TypedResults.Created($"/api/v1/groups/{groupId}/ownership-transfers/{result.Transfer.Id}", result.Transfer)
                : Result(result.Status);
        }).WithName("CreateOwnershipTransfer").WithSummary("Request a local synthetic ownership transfer")
            .Produces<OwnershipTransferView>(201).Produces(400).Produces(401).Produces(403)
            .Produces(404).Produces(409).Produces(429).ProducesProblem(503);

        routes.MapPost("/{transferId:guid}/decision", async Task<IResult> (
            Guid groupId, Guid transferId, DecideOwnershipTransferRequest request, HttpContext context,
            IOwnershipTransfers service, IRealtimeSubscriptionCoordinator coordinator, CancellationToken ct) =>
        {
            if (request.Accept is null) return TypedResults.BadRequest();
            var result = await coordinator.ExecuteOwnershipTransferAsync(groupId,
                token => service.DecideAsync(Actor(context), groupId, transferId, request.Accept.Value,
                    Correlation(context), token), ct);
            return Result(result.Status);
        }).WithName("DecideOwnershipTransfer").WithSummary("Accept or decline an ownership transfer as its recipient")
            .Produces(204).Produces(400).Produces(401).Produces(403).Produces(404).Produces(409)
            .Produces(429).ProducesProblem(503);

        routes.MapDelete("/{transferId:guid}", async Task<IResult> (
            Guid groupId, Guid transferId, HttpContext context, IOwnershipTransfers service, CancellationToken ct) =>
            Result((await service.CancelAsync(Actor(context), groupId, transferId, Correlation(context), ct)).Status))
            .WithName("CancelOwnershipTransfer").WithSummary("Cancel a pending ownership transfer")
            .Produces(204).Produces(401).Produces(403).Produces(404).Produces(409)
            .Produces(429).ProducesProblem(503);
    }

    private static ActorIdentity Actor(HttpContext context) => ActorIdentityResolver.Resolve(context.User)!;
    private static string Correlation(HttpContext context) => context.Response.Headers["X-Correlation-ID"].ToString();

    private static IResult Result(MembershipCommandStatus status) => status switch
    {
        MembershipCommandStatus.Succeeded => TypedResults.NoContent(),
        MembershipCommandStatus.Invalid => TypedResults.BadRequest(),
        MembershipCommandStatus.Forbidden => TypedResults.Forbid(),
        MembershipCommandStatus.NotFound => TypedResults.NotFound(),
        MembershipCommandStatus.Conflict => TypedResults.Conflict(),
        _ => throw new InvalidOperationException("Invalid ownership transfer result."),
    };
}

/// <summary>Identifies a registered recipient for a local ownership request.</summary>
public sealed record CreateOwnershipTransferRequest(Guid RecipientAccountId);

/// <summary>Explicitly accepts or declines an ownership request.</summary>
public sealed record DecideOwnershipTransferRequest(bool? Accept);
