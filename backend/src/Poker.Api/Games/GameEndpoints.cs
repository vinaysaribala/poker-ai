using Poker.Application.Authorization;
using Poker.Application.Games;
using Poker.Api.Realtime;
using Microsoft.AspNetCore.Mvc;

namespace Poker.Api.Games;

public static class GameEndpoints
{
    public static void MapGameAdministration(this RouteGroupBuilder groups)
    {
        groups.MapGet("/{groupId:guid}/games", async Task<IResult> (
            Guid groupId, HttpContext context, IGameService service, CancellationToken ct) =>
        {
            var actor = ActorIdentityResolver.Resolve(context.User);
            return actor is null
                ? TypedResults.Unauthorized()
                : TypedResults.Ok(await service.ListAsync(actor, groupId, ct));
        }).WithName("ListGroupGames").WithSummary("List games in an accessible group")
            .Produces<IReadOnlyList<GameView>>()
            .Produces(StatusCodes.Status401Unauthorized);

        groups.MapGet("/{groupId:guid}/games/{gameId:guid}", async Task<IResult> (
            Guid groupId, Guid gameId, HttpContext context, IGameService service, CancellationToken ct) =>
        {
            var actor = ActorIdentityResolver.Resolve(context.User);
            if (actor is null) return TypedResults.Unauthorized();
            var game = await service.GetAsync(actor, groupId, gameId, ct);
            return game is null ? TypedResults.NotFound() : TypedResults.Ok(game);
        }).WithName("GetGroupGame").WithSummary("Get an immediate game and roster")
            .Produces<GameView>()
            .Produces(StatusCodes.Status401Unauthorized)
            .Produces(StatusCodes.Status404NotFound);

        groups.MapPost("/{groupId:guid}/games", async Task<IResult> (
            Guid groupId, CreateGameRequest request, HttpContext context, IGameService service, CancellationToken ct) =>
        {
            var actor = ActorIdentityResolver.Resolve(context.User);
            if (actor is null) return TypedResults.Unauthorized();
            var input = new CreateGameInput(
                request.ParticipantProfileIds ?? [],
                request.HostProfileId,
                request.ExpectedGroupVersion);
            return GameResult(await service.CreateAsync(
                actor, groupId, input, CorrelationId(context), ct),
                value => TypedResults.Created($"/api/v1/groups/{groupId}/games/{value.Id}", value));
        }).WithName("CreateGroupGame").WithSummary("Create an immediate game from current group defaults")
            .Produces<GameView>(StatusCodes.Status201Created)
            .ProducesValidationProblem()
            .Produces(StatusCodes.Status401Unauthorized)
            .Produces(StatusCodes.Status403Forbidden)
            .Produces(StatusCodes.Status404NotFound);

        groups.MapPost("/{groupId:guid}/games/{gameId:guid}/transitions", async Task<IResult> (
            Guid groupId, Guid gameId, TransitionGameRequest request, HttpContext context, IGameService service, CancellationToken ct) =>
        {
            var actor = ActorIdentityResolver.Resolve(context.User);
            if (actor is null) return TypedResults.Unauthorized();
            return GameResult(await service.TransitionAsync(
                actor, groupId, gameId, request.Operation, request.ExpectedVersion,
                CorrelationId(context), ct), TypedResults.Ok);
        }).WithName("TransitionGroupGame").WithSummary("Start, end, reopen, archive or restore a game")
            .Produces<GameView>()
            .ProducesValidationProblem()
            .Produces(StatusCodes.Status401Unauthorized)
            .Produces(StatusCodes.Status403Forbidden)
            .Produces(StatusCodes.Status404NotFound)
            .Produces(StatusCodes.Status409Conflict);

        groups.MapPost("/{groupId:guid}/games/{gameId:guid}/participants", async Task<IResult> (
            Guid groupId, Guid gameId, AddGameParticipantRequest request, HttpContext context, IGameService service, CancellationToken ct) =>
        {
            var actor = ActorIdentityResolver.Resolve(context.User);
            if (actor is null) return TypedResults.Unauthorized();
            return GameResult(await service.AddParticipantAsync(
                actor, groupId, gameId, request.ProfileId, request.IsHost,
                request.ExpectedVersion, CorrelationId(context), ct),
                value => TypedResults.Ok(value));
        }).WithName("AddGroupGameParticipant").WithSummary("Add a group profile to an active game")
            .Produces<GameView>()
            .ProducesValidationProblem()
            .Produces(StatusCodes.Status401Unauthorized)
            .Produces(StatusCodes.Status403Forbidden)
            .Produces(StatusCodes.Status404NotFound)
            .Produces(StatusCodes.Status409Conflict);

        groups.MapDelete("/{groupId:guid}/games/{gameId:guid}/participants/{participantId:guid}", async Task<IResult> (
            Guid groupId, Guid gameId, Guid participantId, [FromQuery] long expectedVersion,
            HttpContext context, IGameService service, IRealtimeSubscriptionCoordinator coordinator, CancellationToken ct) =>
        {
            var actor = ActorIdentityResolver.Resolve(context.User);
            if (actor is null) return TypedResults.Unauthorized();
            return GameResult(await coordinator.ExecuteParticipantRemovalAsync(token => service.RemoveParticipantAsync(
                actor, groupId, gameId, participantId, expectedVersion,
                CorrelationId(context), token), ct), TypedResults.Ok);
        }).WithName("RemoveGroupGameParticipant").WithSummary("Remove a participant from an active game")
            .Produces<GameView>()
            .ProducesValidationProblem()
            .Produces(StatusCodes.Status401Unauthorized)
            .Produces(StatusCodes.Status403Forbidden)
            .Produces(StatusCodes.Status404NotFound)
            .Produces(StatusCodes.Status409Conflict);

        groups.MapPut("/{groupId:guid}/games/{gameId:guid}/host", async Task<IResult> (
            Guid groupId, Guid gameId, SetGameHostRequest request,
            HttpContext context, IGameService service, CancellationToken ct) =>
        {
            var actor = ActorIdentityResolver.Resolve(context.User);
            if (actor is null) return TypedResults.Unauthorized();
            return GameResult(await service.SetHostAsync(
                actor, groupId, gameId, request.ParticipantId,
                request.ExpectedVersion, CorrelationId(context), ct),
                TypedResults.Ok);
        }).WithName("SetGroupGameHost").WithSummary("Set or clear the participating host")
            .Produces<GameView>()
            .ProducesValidationProblem()
            .Produces(StatusCodes.Status401Unauthorized)
            .Produces(StatusCodes.Status403Forbidden)
            .Produces(StatusCodes.Status404NotFound)
            .Produces(StatusCodes.Status409Conflict);
    }

    private static string CorrelationId(HttpContext context) =>
        context.Response.Headers["X-Correlation-ID"].ToString();

    private static IResult GameResult<T>(GameResult<T> result, Func<T, IResult> success) =>
        result.Status switch
        {
            GameCommandStatus.Succeeded when result.Value is not null => success(result.Value),
            GameCommandStatus.Invalid when result.Errors is not null =>
                TypedResults.ValidationProblem(result.Errors.ToDictionary(item => item.Key, item => item.Value)),
            GameCommandStatus.NotFound => TypedResults.NotFound(),
            GameCommandStatus.Forbidden => TypedResults.Forbid(),
            GameCommandStatus.Conflict => TypedResults.Conflict(),
            _ => throw new InvalidOperationException("Invalid game command result."),
        };
}

public sealed record CreateGameRequest(
    IReadOnlyList<Guid>? ParticipantProfileIds,
    Guid? HostProfileId,
    long? ExpectedGroupVersion);

public sealed record TransitionGameRequest(string Operation, long? ExpectedVersion);

public sealed record AddGameParticipantRequest(
    Guid ProfileId,
    bool IsHost,
    long? ExpectedVersion);

public sealed record RemoveGameParticipantRequest(long? ExpectedVersion);

public sealed record SetGameHostRequest(Guid? ParticipantId, long? ExpectedVersion);
