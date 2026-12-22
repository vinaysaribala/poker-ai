using Poker.Application.Authorization;

namespace Poker.Application.Games;

public enum GameCommandStatus
{
    Succeeded,
    NotFound,
    Forbidden,
    Conflict,
    Invalid,
}

public sealed record GameParticipantView(
    Guid Id,
    Guid ProfileId,
    string DisplayName,
    int JoinOrder,
    bool IsHost);

public sealed record GameView(
    Guid Id,
    Guid GroupId,
    string CurrencyCode,
    string TimeZoneId,
    decimal BuyInAmount,
    long PointsPerBuyIn,
    string State,
    DateTimeOffset StartedAt,
    DateTimeOffset? EndedAt,
    long RowVersion,
    IReadOnlyList<GameParticipantView> Participants);

public sealed record CreateGameInput(
    IReadOnlyList<Guid> ParticipantProfileIds,
    Guid? HostProfileId,
    long? ExpectedGroupVersion);

public sealed record GameResult<T>(
    GameCommandStatus Status,
    T? Value = default,
    IReadOnlyDictionary<string, string[]>? Errors = null);

public interface IGameStore
{
    Task<IReadOnlyList<GameView>> ListAsync(ActorIdentity actor, Guid groupId, CancellationToken cancellationToken);
    Task<GameView?> GetAsync(ActorIdentity actor, Guid groupId, Guid gameId, CancellationToken cancellationToken);
    Task<GameResult<GameView>> CreateAsync(ActorIdentity actor, Guid groupId, CreateGameInput input, string correlationId, CancellationToken cancellationToken);
    Task<GameResult<GameView>> TransitionAsync(ActorIdentity actor, Guid groupId, Guid gameId, string operation, long? expectedVersion, string correlationId, CancellationToken cancellationToken);
    Task<GameResult<GameView>> AddParticipantAsync(ActorIdentity actor, Guid groupId, Guid gameId, Guid profileId, bool isHost, long? expectedVersion, string correlationId, CancellationToken cancellationToken);
    Task<GameResult<GameView>> RemoveParticipantAsync(ActorIdentity actor, Guid groupId, Guid gameId, Guid participantId, long? expectedVersion, string correlationId, CancellationToken cancellationToken);
    Task<GameResult<GameView>> SetHostAsync(ActorIdentity actor, Guid groupId, Guid gameId, Guid? participantId, long? expectedVersion, string correlationId, CancellationToken cancellationToken);
}

public interface IGameService
{
    Task<IReadOnlyList<GameView>> ListAsync(ActorIdentity actor, Guid groupId, CancellationToken cancellationToken);
    Task<GameView?> GetAsync(ActorIdentity actor, Guid groupId, Guid gameId, CancellationToken cancellationToken);
    Task<GameResult<GameView>> CreateAsync(ActorIdentity actor, Guid groupId, CreateGameInput input, string correlationId, CancellationToken cancellationToken);
    Task<GameResult<GameView>> TransitionAsync(ActorIdentity actor, Guid groupId, Guid gameId, string operation, long? expectedVersion, string correlationId, CancellationToken cancellationToken);
    Task<GameResult<GameView>> AddParticipantAsync(ActorIdentity actor, Guid groupId, Guid gameId, Guid profileId, bool isHost, long? expectedVersion, string correlationId, CancellationToken cancellationToken);
    Task<GameResult<GameView>> RemoveParticipantAsync(ActorIdentity actor, Guid groupId, Guid gameId, Guid participantId, long? expectedVersion, string correlationId, CancellationToken cancellationToken);
    Task<GameResult<GameView>> SetHostAsync(ActorIdentity actor, Guid groupId, Guid gameId, Guid? participantId, long? expectedVersion, string correlationId, CancellationToken cancellationToken);
}
