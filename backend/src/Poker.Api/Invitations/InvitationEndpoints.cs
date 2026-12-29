using Microsoft.EntityFrameworkCore;
using Npgsql;
using Poker.Application.Authorization;

namespace Poker.Api.Invitations;

public static class InvitationEndpoints
{
    public static void MapInvitations(this WebApplication app)
    {
        var routes = app.MapGroup("/api/v1").WithTags("Local invitations")
            .RequireAuthorization().RequireRateLimiting("invitations");
        routes.AddEndpointFilter(async (context, next) =>
        {
            context.HttpContext.Response.Headers.CacheControl = "no-store";
            if (ActorIdentityResolver.Resolve(context.HttpContext.User) is null)
                return TypedResults.Unauthorized();
            if (!context.HttpContext.RequestServices.GetRequiredService<LocalInvitationOptions>().Enabled)
                return TypedResults.Problem(statusCode: 503,
                    title: "Invitation provider validation is incomplete. Local capture is disabled.");
            try { return await next(context); }
            catch (DbUpdateConcurrencyException)
            {
                return TypedResults.Conflict();
            }
            catch (PostgresException exception) when (exception.SqlState is
                PostgresErrorCodes.SerializationFailure or PostgresErrorCodes.DeadlockDetected)
            {
                return TypedResults.Conflict();
            }
        });

        const string claims = "/groups/{groupId:guid}/claims";
        Document<ClaimManagement>(routes.MapGet(claims, async (
            Guid groupId, HttpContext context, IProfileClaims service, CancellationToken ct) =>
            ToHttp(await service.ListClaimsAsync(Actor(context), groupId, ct))),
            "ListProfileClaims", "Read the group claim code and pending matches as owner");
        Document<ClaimCode>(routes.MapPost(claims + "/code", async (
            Guid groupId, HttpContext context, IProfileClaims service, CancellationToken ct) =>
            ToHttp(await service.RotateCodeAsync(Actor(context), groupId, Correlation(context), ct))),
            "RotateClaimCode", "Replace the group claim code and invalidate outstanding requests");
        Document<bool>(routes.MapPut(claims + "/contacts/{profileId:guid}", async (
            Guid groupId, Guid profileId, SaveClaimContact request, HttpContext context, IProfileClaims service, CancellationToken ct) =>
            ToHttp(await service.SaveContactAsync(Actor(context), groupId, profileId, request, Correlation(context), ct))),
            "SaveClaimContacts", "Replace synthetic contact details as owner");
        Document<ClaimReceipt>(routes.MapPost("/claims/start", async (
            StartClaim request, HttpContext context, IProfileClaims service, CancellationToken ct) =>
            ToHttp(await service.StartClaimAsync(Actor(context), request, ct))),
            "StartProfileClaim", "Queue a synthetic local contact challenge");
        Document<bool>(routes.MapPost("/claims/verify", async (
            VerifyClaim request, HttpContext context, IProfileClaims service, CancellationToken ct) =>
            ToHttp(await service.VerifyClaimAsync(Actor(context), request, Correlation(context), ct))),
            "VerifyProfileClaim", "Verify contact control without disclosing profile matches");
        Document<bool>(routes.MapPost(claims + "/requests/{requestId:guid}/decision", async (
            Guid groupId, Guid requestId, ClaimDecision request, HttpContext context, IProfileClaims service, CancellationToken ct) =>
            ToHttp(await service.DecideClaimAsync(Actor(context), groupId, requestId, request, Correlation(context), ct))),
            "DecideProfileClaim", "Approve a verified profile match or decline the request as owner");

        const string groupPath = "/groups/{groupId:guid}/invitations";
        Document<InvitationManagement>(routes.MapGet(groupPath, async Task<IResult> (
            Guid groupId, HttpContext context, IInvitations service, CancellationToken ct) =>
            ToHttp(await service.ReadAsync(Actor(context), groupId, ct))),
            "ReadInvitations", "Read authorized local invitations and pending requests");

        Document<InvitationSummary>(routes.MapGet(groupPath + "/{invitationId:guid}", async Task<IResult> (
            Guid groupId, Guid invitationId, HttpContext context, IInvitations service, CancellationToken ct) =>
        {
            var result = await service.ReadAsync(Actor(context), groupId, ct);
            if (result.Status != InvitationStatus.Succeeded) return ToHttp(result);
            var invitation = result.Value!.Invitations.FirstOrDefault(x => x.Id == invitationId);
            return invitation is null ? TypedResults.NotFound() : TypedResults.Ok(invitation);
        }), "ReadInvitation", "Read an authorized local invitation without its secret");

        Document<InvitationCreated>(routes.MapPost(groupPath, async Task<IResult> (
            Guid groupId, CreateInvitationRequest request, HttpContext context, IInvitations service, CancellationToken ct) =>
        {
            var result = await service.CreateAsync(Actor(context), groupId, request, Correlation(context), ct);
            return result.Status == InvitationStatus.Succeeded
                ? TypedResults.Created($"/api/v1/groups/{groupId}/invitations/{result.Value!.Id}", result.Value)
                : ToHttp(result);
        }), "CreateInvitation", "Create a single-use local invitation; synthetic email is queued, not sent", 201);

        Document<bool>(routes.MapDelete(groupPath + "/{invitationId:guid}", async Task<IResult> (
            Guid groupId, Guid invitationId, HttpContext context, IInvitations service, CancellationToken ct) =>
        {
            var result = await service.RevokeAsync(Actor(context), groupId, invitationId, Correlation(context), ct);
            return result.Status == InvitationStatus.Succeeded ? TypedResults.NoContent() : ToHttp(result);
        }), "RevokeInvitation", "Revoke an invitation and block pending acceptance", 204);

        Document<InvitationPolicyUpdated>(routes.MapPut(groupPath + "/policy", async Task<IResult> (
            Guid groupId, InvitationPolicyRequest request, HttpContext context, IInvitations service, CancellationToken ct) =>
            ToHttp(await service.SetPolicyAsync(Actor(context), groupId, request, Correlation(context), ct))),
            "UpdateInvitationPolicy", "Configure email membership approval as group owner");

        Document<InvitationAcceptance>(routes.MapPost("/invitations/accept", async Task<IResult> (
            AcceptInvitationRequest request, HttpContext context, IInvitations service, CancellationToken ct) =>
            ToHttp(await service.AcceptAsync(Actor(context), request, Correlation(context), ct))),
            "AcceptInvitation", "Explicitly accept; email requires an account-bound mailbox challenge");

        Document<InvitationAcceptance>(routes.MapPost("/invitations/verify", async Task<IResult> (
            VerifyInvitationRequest request, HttpContext context, IInvitations service, CancellationToken ct) =>
            ToHttp(await service.VerifyAsync(Actor(context), request, Correlation(context), ct))),
            "VerifyInvitationEmail", "Verify a synthetic email challenge for the accepting account");

        Document<InvitationAcceptance>(routes.MapPost(groupPath + "/requests/{requestId:guid}/decision", async Task<IResult> (
            Guid groupId, Guid requestId, DecideInvitationRequest request,
            HttpContext context, IInvitations service, CancellationToken ct) =>
            ToHttp(await service.DecideAsync(Actor(context), groupId, requestId, request, Correlation(context), ct))),
            "DecideInvitationRequest", "Decide membership or reject a retired profile claim");
    }

    private static ActorIdentity Actor(HttpContext context) => ActorIdentityResolver.Resolve(context.User)!;
    private static string Correlation(HttpContext context) => context.Response.Headers["X-Correlation-ID"].ToString();

    private static void Document<T>(RouteHandlerBuilder route, string name, string summary, int success = 200)
    {
        route.WithName(name).WithSummary(summary);
        if (success == 204) route.Produces(204);
        else route.Produces<T>(success);
        route.ProducesValidationProblem().Produces(401).Produces(403).Produces(404).Produces(409).Produces(429).ProducesProblem(503);
    }

    private static IResult ToHttp<T>(InvitationResult<T> result) => result.Status switch
    {
        InvitationStatus.Succeeded => TypedResults.Ok(result.Value),
        InvitationStatus.NotFound => TypedResults.NotFound(),
        InvitationStatus.Forbidden => TypedResults.Forbid(),
        InvitationStatus.Invalid => TypedResults.ValidationProblem(new Dictionary<string, string[]>
        {
            ["invitation"] = ["Check the invitation, synthetic .invalid email, and explicit identity-verification confirmation."],
        }),
        InvitationStatus.Unavailable => TypedResults.Problem(statusCode: 503, title: "This local invitation operation is unavailable."),
        _ => TypedResults.Conflict(),
    };
}
