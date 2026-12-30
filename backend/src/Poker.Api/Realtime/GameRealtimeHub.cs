using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;
using Poker.Application.Authorization;
using Poker.Application.Games;

namespace Poker.Api.Realtime;

[Authorize]
public sealed class GameRealtimeHub(
    IGroupMembershipStore membershipStore,
    IGameService gameService,
    IRealtimeSubscriptionCoordinator coordinator) : Hub
{
    public Task<bool> SubscribeGroup(Guid groupId) =>
        coordinator.SubscribeGroupAsync(
            Context.ConnectionId,
            groupId,
            async cancellationToken =>
            {
                var principal = Context.User;
                if (principal is null)
                {
                    return null;
                }

                var actor = ActorIdentityResolver.Resolve(principal);
                if (actor is null)
                {
                    return null;
                }

                var access = await membershipStore.GetAccessStateAsync(
                    actor,
                    groupId,
                    cancellationToken);
                return access?.AccountId;
            },
            Context.Abort,
            Context.ConnectionAborted);

    public Task<bool> SubscribeGame(Guid groupId, Guid gameId) =>
        coordinator.SubscribeGameAsync(
            Context.ConnectionId,
            groupId,
            gameId,
            async cancellationToken =>
            {
                var principal = Context.User;
                if (principal is null)
                {
                    return null;
                }

                var actor = ActorIdentityResolver.Resolve(principal);
                if (actor is null)
                {
                    return null;
                }

                var access = await membershipStore.GetAccessStateAsync(
                    actor,
                    groupId,
                    cancellationToken);
                if (access is null
                    || await gameService.GetAsync(actor, groupId, gameId, cancellationToken) is null)
                {
                    return null;
                }

                return access.AccountId;
            },
            Context.Abort,
            Context.ConnectionAborted);

    public Task UnsubscribeGroup(Guid groupId) =>
        coordinator.UnsubscribeGroupAsync(
            Context.ConnectionId,
            groupId,
            Context.ConnectionAborted);

    public Task UnsubscribeGame(Guid groupId, Guid gameId) =>
        coordinator.UnsubscribeGameAsync(
            Context.ConnectionId,
            groupId,
            gameId,
            Context.ConnectionAborted);

    public override async Task OnDisconnectedAsync(Exception? exception)
    {
        await coordinator.DisconnectAsync(Context.ConnectionId, CancellationToken.None);
        await base.OnDisconnectedAsync(exception);
    }
}
