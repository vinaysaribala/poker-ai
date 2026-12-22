using Poker.Application.Authorization;
using Poker.Application.Groups;
using Poker.Domain.Authorization;

namespace Poker.Api.Groups;

public static class GroupEndpoints
{
    public static void MapGroupAdministration(this RouteGroupBuilder groups)
    {
        groups.MapGet("/", async Task<IResult> (HttpContext context, IGroupService service, CancellationToken ct) =>
        {
            var actor = ActorIdentityResolver.Resolve(context.User);
            return actor is null ? TypedResults.Unauthorized() : TypedResults.Ok(await service.ListAsync(actor, ct));
        }).WithName("ListGroups").WithSummary("List the current account's groups")
            .Produces<IReadOnlyList<GroupSettings>>().Produces(StatusCodes.Status401Unauthorized);

        groups.MapGet("/{groupId:guid}", async Task<IResult> (Guid groupId, HttpContext context, IGroupService service, CancellationToken ct) =>
        {
            var actor = ActorIdentityResolver.Resolve(context.User);
            if (actor is null) return TypedResults.Unauthorized();
            var group = await service.GetAsync(actor, groupId, ct);
            return group is null ? TypedResults.NotFound() : TypedResults.Ok(group);
        }).WithName("GetGroupSettings").WithSummary("Get current group settings")
            .Produces<GroupSettings>().Produces(StatusCodes.Status401Unauthorized).Produces(StatusCodes.Status404NotFound);

        groups.MapPost("/", async Task<IResult> (CreateGroupRequest request, HttpContext context, IGroupService service, CancellationToken ct) =>
        {
            var actor = ActorIdentityResolver.Resolve(context.User);
            if (actor is null) return TypedResults.Unauthorized();
            var input = new GroupSettingsInput(request.Name, "USD", request.TimeZoneId, 10m, 200, PlayerEntryMode.OrganizerOnly, null);
            var result = await service.CreateAsync(actor, input, CorrelationId(context), ct);
            return Result(result, value => TypedResults.Created($"/api/v1/groups/{value.Id}", value));
        }).WithName("CreateGroup").WithSummary("Create a group with approved defaults")
            .Produces<GroupSettings>(StatusCodes.Status201Created).ProducesValidationProblem()
            .Produces(StatusCodes.Status401Unauthorized).Produces(StatusCodes.Status403Forbidden);

        groups.MapPut("/{groupId:guid}", async Task<IResult> (Guid groupId, UpdateGroupSettingsRequest request, HttpContext context, IGroupService service, CancellationToken ct) =>
        {
            var actor = ActorIdentityResolver.Resolve(context.User);
            if (actor is null) return TypedResults.Unauthorized();
            var input = new GroupSettingsInput(request.Name, request.CurrencyCode, request.TimeZoneId,
                request.DefaultBuyInAmount, request.DefaultPointsPerBuyIn, request.PlayerEntryMode, request.ExpectedVersion);
            var result = await service.UpdateAsync(actor, groupId, input, CorrelationId(context), ct);
            return Result(result, TypedResults.Ok);
        }).WithName("UpdateGroupSettings").WithSummary("Update group settings with the current version")
            .Produces<GroupSettings>().ProducesValidationProblem().Produces(StatusCodes.Status401Unauthorized)
            .Produces(StatusCodes.Status403Forbidden).Produces(StatusCodes.Status404NotFound).Produces(StatusCodes.Status409Conflict);

        groups.MapGet("/{groupId:guid}/profiles", async Task<IResult> (Guid groupId, HttpContext context, IGroupService service, CancellationToken ct) =>
        {
            var actor = ActorIdentityResolver.Resolve(context.User);
            if (actor is null) return TypedResults.Unauthorized();
            return Result(await service.ListProfilesAsync(actor, groupId, ct), TypedResults.Ok);
        }).WithName("ListGroupProfiles").WithSummary("List group profiles for an organizer")
            .Produces<IReadOnlyList<GroupProfile>>().Produces(StatusCodes.Status401Unauthorized)
            .Produces(StatusCodes.Status403Forbidden).Produces(StatusCodes.Status404NotFound);

        groups.MapGet("/{groupId:guid}/profiles/{profileId:guid}", async Task<IResult> (Guid groupId, Guid profileId, HttpContext context, IGroupService service, CancellationToken ct) =>
        {
            var actor = ActorIdentityResolver.Resolve(context.User);
            if (actor is null) return TypedResults.Unauthorized();
            var result = await service.ListProfilesAsync(actor, groupId, ct);
            if (result.Status != GroupCommandStatus.Succeeded)
                return Result(result, TypedResults.Ok);
            var profile = result.Value!.SingleOrDefault(item => item.Id == profileId);
            return profile is null ? TypedResults.NotFound() : TypedResults.Ok(profile);
        }).WithName("GetGroupProfile").WithSummary("Get a group profile for an organizer")
            .Produces<GroupProfile>().Produces(StatusCodes.Status401Unauthorized)
            .Produces(StatusCodes.Status403Forbidden).Produces(StatusCodes.Status404NotFound);

        groups.MapPost("/{groupId:guid}/profiles", async Task<IResult> (Guid groupId, SaveGroupProfileRequest request, HttpContext context, IGroupService service, CancellationToken ct) =>
        {
            var actor = ActorIdentityResolver.Resolve(context.User);
            if (actor is null) return TypedResults.Unauthorized();
            var result = await service.SaveProfileAsync(actor, groupId, null, request.DisplayName, request.ExpectedVersion, CorrelationId(context), ct);
            return Result(result, value => TypedResults.Created($"/api/v1/groups/{groupId}/profiles/{value.Id}", value));
        }).WithName("CreateGroupProfile").WithSummary("Create an accountless group profile")
            .Produces<GroupProfile>(StatusCodes.Status201Created).ProducesValidationProblem()
            .Produces(StatusCodes.Status401Unauthorized).Produces(StatusCodes.Status403Forbidden).Produces(StatusCodes.Status404NotFound);

        groups.MapPut("/{groupId:guid}/profiles/{profileId:guid}", async Task<IResult> (Guid groupId, Guid profileId, SaveGroupProfileRequest request, HttpContext context, IGroupService service, CancellationToken ct) =>
        {
            var actor = ActorIdentityResolver.Resolve(context.User);
            if (actor is null) return TypedResults.Unauthorized();
            return Result(await service.SaveProfileAsync(actor, groupId, profileId, request.DisplayName, request.ExpectedVersion, CorrelationId(context), ct), TypedResults.Ok);
        }).WithName("UpdateGroupProfile").WithSummary("Update an accountless group profile")
            .Produces<GroupProfile>().ProducesValidationProblem().Produces(StatusCodes.Status401Unauthorized)
            .Produces(StatusCodes.Status403Forbidden).Produces(StatusCodes.Status404NotFound).Produces(StatusCodes.Status409Conflict);
    }

    private static string CorrelationId(HttpContext context) => context.Response.Headers["X-Correlation-ID"].ToString();

    private static IResult Result<T>(GroupResult<T> result, Func<T, IResult> success) =>
        result.Status switch
        {
            GroupCommandStatus.Succeeded when result.Value is not null => success(result.Value),
            GroupCommandStatus.Invalid when result.Errors is not null =>
                TypedResults.ValidationProblem(result.Errors.ToDictionary(item => item.Key, item => item.Value)),
            GroupCommandStatus.NotFound => TypedResults.NotFound(),
            GroupCommandStatus.Forbidden => TypedResults.Forbid(),
            GroupCommandStatus.Conflict => TypedResults.Conflict(),
            _ => throw new InvalidOperationException("Invalid group command result."),
        };
}

/// <summary>Creates a group in the creator's time zone.</summary>
public sealed record CreateGroupRequest(string? Name, string? TimeZoneId);

/// <summary>Replaces group settings after verifying the current version.</summary>
public sealed record UpdateGroupSettingsRequest(
    string? Name, string? CurrencyCode, string? TimeZoneId, decimal? DefaultBuyInAmount,
    long? DefaultPointsPerBuyIn, PlayerEntryMode? PlayerEntryMode, long? ExpectedVersion);

/// <summary>Creates or updates an accountless profile.</summary>
public sealed record SaveGroupProfileRequest(string? DisplayName, long? ExpectedVersion);
