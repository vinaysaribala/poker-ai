using Poker.Application.Authorization;
using Poker.Application.Games;

namespace Poker.Api.Realtime;

public interface IRealtimeSubscriptionCoordinator
{
    Task<bool> SubscribeGroupAsync(
        string connectionId,
        Guid groupId,
        Func<CancellationToken, Task<Guid?>> authorize,
        Action abortConnection,
        CancellationToken cancellationToken);

    Task<bool> SubscribeGameAsync(
        string connectionId,
        Guid groupId,
        Guid gameId,
        Func<CancellationToken, Task<Guid?>> authorize,
        Action abortConnection,
        CancellationToken cancellationToken);

    Task UnsubscribeGroupAsync(
        string connectionId,
        Guid groupId,
        CancellationToken cancellationToken);

    Task UnsubscribeGameAsync(
        string connectionId,
        Guid groupId,
        Guid gameId,
        CancellationToken cancellationToken);

    Task<MembershipCommandStatus> ExecuteAccessChangeAsync(
        Guid groupId,
        Guid accountId,
        Func<CancellationToken, Task<MembershipCommandStatus>> revoke,
        CancellationToken cancellationToken);

    Task<OwnershipTransferResult> ExecuteOwnershipTransferAsync(
        Guid groupId,
        Func<CancellationToken, Task<OwnershipTransferResult>> decide,
        CancellationToken cancellationToken);

    Task<GameResult<GameView>> ExecuteParticipantRemovalAsync(
        Func<CancellationToken, Task<GameResult<GameView>>> remove,
        CancellationToken cancellationToken);

    Task PublishAsync(
        RealtimeResourceChanged change,
        CancellationToken cancellationToken);

    Task DisconnectAsync(
        string connectionId,
        CancellationToken cancellationToken);
}
