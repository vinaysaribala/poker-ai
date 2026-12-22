using Poker.Application.Authorization;

namespace Poker.Application.Games;

public sealed class GameService(IGameStore store) : IGameService
{
    public Task<IReadOnlyList<GameView>> ListAsync(ActorIdentity actor, Guid groupId, CancellationToken cancellationToken) =>
        store.ListAsync(actor, groupId, cancellationToken);

    public Task<GameView?> GetAsync(ActorIdentity actor, Guid groupId, Guid gameId, CancellationToken cancellationToken) =>
        store.GetAsync(actor, groupId, gameId, cancellationToken);

    public Task<GameResult<GameView>> CreateAsync(ActorIdentity actor, Guid groupId, CreateGameInput input, string correlationId, CancellationToken cancellationToken)
    {
        var errors = new Dictionary<string, string[]>();
        if (input.ParticipantProfileIds.Count != input.ParticipantProfileIds.Distinct().Count())
            errors["participantProfileIds"] = ["A participant profile can be added only once."];
        if (input.HostProfileId is Guid hostId && !input.ParticipantProfileIds.Contains(hostId))
            errors["hostProfileId"] = ["The host must be one of the game participants."];
        return errors.Count > 0
            ? Task.FromResult(new GameResult<GameView>(GameCommandStatus.Invalid, Errors: errors))
            : store.CreateAsync(actor, groupId, input, correlationId, cancellationToken);
    }

    public Task<GameResult<GameView>> TransitionAsync(ActorIdentity actor, Guid groupId, Guid gameId, string operation, long? expectedVersion, string correlationId, CancellationToken cancellationToken)
    {
        if (operation is not ("start" or "end" or "reopen" or "archive" or "restore"))
        {
            return Task.FromResult(new GameResult<GameView>(
                GameCommandStatus.Invalid,
                Errors: new Dictionary<string, string[]> { ["operation"] = ["Select a valid game lifecycle operation."] }));
        }
        if (expectedVersion is not > 0)
        {
            return Task.FromResult(new GameResult<GameView>(
                GameCommandStatus.Invalid,
                Errors: new Dictionary<string, string[]> { ["expectedVersion"] = ["The current game version is required."] }));
        }
        return store.TransitionAsync(actor, groupId, gameId, operation, expectedVersion, correlationId, cancellationToken);
    }

    public Task<GameResult<GameView>> AddParticipantAsync(ActorIdentity actor, Guid groupId, Guid gameId, Guid profileId, bool isHost, long? expectedVersion, string correlationId, CancellationToken cancellationToken)
    {
        if (profileId == Guid.Empty)
        {
            return Task.FromResult(new GameResult<GameView>(
                GameCommandStatus.Invalid,
                Errors: new Dictionary<string, string[]> { ["profileId"] = ["Select a profile."] }));
        }
        if (expectedVersion is not > 0)
        {
            return Task.FromResult(new GameResult<GameView>(
                GameCommandStatus.Invalid,
                Errors: new Dictionary<string, string[]> { ["expectedVersion"] = ["The current game version is required."] }));
        }
        return store.AddParticipantAsync(actor, groupId, gameId, profileId, isHost, expectedVersion, correlationId, cancellationToken);
    }

    public Task<GameResult<GameView>> RemoveParticipantAsync(ActorIdentity actor, Guid groupId, Guid gameId, Guid participantId, long? expectedVersion, string correlationId, CancellationToken cancellationToken)
    {
        if (expectedVersion is not > 0)
        {
            return Task.FromResult(new GameResult<GameView>(
                GameCommandStatus.Invalid,
                Errors: new Dictionary<string, string[]> { ["expectedVersion"] = ["The current game version is required."] }));
        }
        return store.RemoveParticipantAsync(actor, groupId, gameId, participantId, expectedVersion, correlationId, cancellationToken);
    }

    public Task<GameResult<GameView>> SetHostAsync(ActorIdentity actor, Guid groupId, Guid gameId, Guid? participantId, long? expectedVersion, string correlationId, CancellationToken cancellationToken)
    {
        if (expectedVersion is not > 0)
        {
            return Task.FromResult(new GameResult<GameView>(
                GameCommandStatus.Invalid,
                Errors: new Dictionary<string, string[]> { ["expectedVersion"] = ["The current game version is required."] }));
        }
        return store.SetHostAsync(actor, groupId, gameId, participantId, expectedVersion, correlationId, cancellationToken);
    }
}
