using Poker.Application.Authorization;

namespace Poker.Api.Realtime;

public interface IRealtimeSubscriptionCoordinator
{
    Task<bool> SubscribeGroupAsync(
        string connectionId,
        Guid groupId,
        Func<CancellationToken, Task<Guid?>> authorize,
        CancellationToken cancellationToken);

    Task<bool> SubscribeGameAsync(
        string connectionId,
        Guid groupId,
        Guid gameId,
        Func<CancellationToken, Task<Guid?>> authorize,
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

    Task PublishAsync(
        RealtimeResourceChanged change,
        CancellationToken cancellationToken);

    Task DisconnectAsync(
        string connectionId,
        CancellationToken cancellationToken);
}
