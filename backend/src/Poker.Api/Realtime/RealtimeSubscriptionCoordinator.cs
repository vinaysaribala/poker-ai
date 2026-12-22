using Microsoft.AspNetCore.SignalR;
using Poker.Application.Authorization;

namespace Poker.Api.Realtime;

public sealed class RealtimeSubscriptionCoordinator(
    IHubContext<GameRealtimeHub> hubContext,
    ILogger<RealtimeSubscriptionCoordinator> logger) : IRealtimeSubscriptionCoordinator
{
    private readonly SemaphoreSlim _gate = new(1, 1);
    private readonly Dictionary<string, ConnectionSubscriptions> _connections = [];

    public async Task<bool> SubscribeGroupAsync(
        string connectionId,
        Guid groupId,
        Func<CancellationToken, Task<Guid?>> authorize,
        CancellationToken cancellationToken)
    {
        await _gate.WaitAsync(cancellationToken);
        try
        {
            var accountId = await authorize(cancellationToken);
            if (accountId is null)
            {
                return false;
            }

            var subscriptions = GetOrCreate(connectionId, accountId.Value);
            if (subscriptions is null)
            {
                return false;
            }

            if (!subscriptions.Groups.Contains(groupId))
            {
                try
                {
                    await hubContext.Groups.AddToGroupAsync(
                        connectionId,
                        GroupName(groupId),
                        cancellationToken);
                    subscriptions.Groups.Add(groupId);
                }
                catch
                {
                    RemoveEmptyConnection(connectionId, subscriptions);
                    throw;
                }
            }

            return true;
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task<bool> SubscribeGameAsync(
        string connectionId,
        Guid groupId,
        Guid gameId,
        Func<CancellationToken, Task<Guid?>> authorize,
        CancellationToken cancellationToken)
    {
        await _gate.WaitAsync(cancellationToken);
        try
        {
            var accountId = await authorize(cancellationToken);
            if (accountId is null)
            {
                return false;
            }

            var subscriptions = GetOrCreate(connectionId, accountId.Value);
            if (subscriptions is null)
            {
                return false;
            }

            var game = new GameSubscription(groupId, gameId);
            if (!subscriptions.Games.Contains(game))
            {
                try
                {
                    await hubContext.Groups.AddToGroupAsync(
                        connectionId,
                        GameName(groupId, gameId),
                        cancellationToken);
                    subscriptions.Games.Add(game);
                }
                catch
                {
                    RemoveEmptyConnection(connectionId, subscriptions);
                    throw;
                }
            }

            return true;
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task UnsubscribeGroupAsync(
        string connectionId,
        Guid groupId,
        CancellationToken cancellationToken)
    {
        await _gate.WaitAsync(cancellationToken);
        try
        {
            if (!_connections.TryGetValue(connectionId, out var subscriptions))
            {
                return;
            }

            if (subscriptions.Groups.Contains(groupId))
            {
                subscriptions.Groups.Remove(groupId);
                await hubContext.Groups.RemoveFromGroupAsync(
                    connectionId,
                    GroupName(groupId),
                    cancellationToken);
            }

            foreach (var game in subscriptions.Games.Where(item => item.GroupId == groupId).ToArray())
            {
                subscriptions.Games.Remove(game);
                await hubContext.Groups.RemoveFromGroupAsync(
                    connectionId,
                    GameName(game.GroupId, game.GameId),
                    cancellationToken);
            }

            RemoveEmptyConnection(connectionId, subscriptions);
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task UnsubscribeGameAsync(
        string connectionId,
        Guid groupId,
        Guid gameId,
        CancellationToken cancellationToken)
    {
        await _gate.WaitAsync(cancellationToken);
        try
        {
            if (!_connections.TryGetValue(connectionId, out var subscriptions))
            {
                return;
            }

            var game = new GameSubscription(groupId, gameId);
            if (subscriptions.Games.Contains(game))
            {
                subscriptions.Games.Remove(game);
                await hubContext.Groups.RemoveFromGroupAsync(
                    connectionId,
                    GameName(groupId, gameId),
                    cancellationToken);
            }

            RemoveEmptyConnection(connectionId, subscriptions);
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task<MembershipCommandStatus> ExecuteAccessChangeAsync(
        Guid groupId,
        Guid accountId,
        Func<CancellationToken, Task<MembershipCommandStatus>> revoke,
        CancellationToken cancellationToken)
    {
        await _gate.WaitAsync(cancellationToken);
        try
        {
            var status = await revoke(cancellationToken);
            if (status != MembershipCommandStatus.Succeeded)
            {
                return status;
            }

            var evicted = new List<(string ConnectionId, bool Group, GameSubscription[] Games)>();
            foreach (var (connectionId, subscriptions) in _connections
                .Where(item => item.Value.AccountId == accountId)
                .ToArray())
            {
                var hadGroup = subscriptions.Groups.Remove(groupId);
                var games = subscriptions.Games
                    .Where(item => item.GroupId == groupId)
                    .ToArray();
                foreach (var game in games)
                {
                    subscriptions.Games.Remove(game);
                }

                RemoveEmptyConnection(connectionId, subscriptions);
                if (hadGroup || games.Length > 0)
                {
                    evicted.Add((connectionId, hadGroup, games));
                }
            }

            foreach (var (connectionId, hadGroup, games) in evicted)
            {
                if (hadGroup)
                {
                    await TryCleanupAsync(() => hubContext.Groups.RemoveFromGroupAsync(
                        connectionId, GroupName(groupId), CancellationToken.None));
                }
                foreach (var game in games)
                {
                    await TryCleanupAsync(() => hubContext.Groups.RemoveFromGroupAsync(
                        connectionId, GameName(game.GroupId, game.GameId), CancellationToken.None));
                }

                await TryCleanupAsync(() => hubContext.Clients.Client(connectionId).SendAsync(
                    "AccessChanged", new RealtimeAccessChanged(groupId), CancellationToken.None));
            }

            return status;
        }
        finally
        {
            _gate.Release();
        }
    }

    private async Task TryCleanupAsync(Func<Task> cleanup)
    {
        try
        {
            await cleanup();
        }
        catch (Exception exception)
        {
            logger.LogError(exception, "Realtime subscription cleanup failed after an access change.");
        }
    }

    public async Task PublishAsync(
        RealtimeResourceChanged change,
        CancellationToken cancellationToken)
    {
        await _gate.WaitAsync(cancellationToken);
        try
        {
            var groupConnections = _connections
                .Where(item => item.Value.Groups.Contains(change.GroupId))
                .Select(item => item.Key)
                .ToArray();
            await SendToConnectionsAsync(
                groupConnections,
                "GroupChanged",
                change,
                cancellationToken);

            if (change.ResourceType == "game" && change.ResourceId is Guid gameId)
            {
                var gameConnections = _connections
                    .Where(item => item.Value.Games.Contains(
                        new GameSubscription(change.GroupId, gameId)))
                    .Select(item => item.Key)
                    .ToArray();
                await SendToConnectionsAsync(
                    gameConnections,
                    "GameChanged",
                    change,
                    cancellationToken);
            }
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task DisconnectAsync(
        string connectionId,
        CancellationToken cancellationToken)
    {
        await _gate.WaitAsync(cancellationToken);
        try
        {
            _connections.Remove(connectionId);
        }
        finally
        {
            _gate.Release();
        }
    }

    private ConnectionSubscriptions? GetOrCreate(string connectionId, Guid accountId)
    {
        if (_connections.TryGetValue(connectionId, out var existing))
        {
            return existing.AccountId == accountId ? existing : null;
        }

        var subscriptions = new ConnectionSubscriptions(accountId);
        _connections.Add(connectionId, subscriptions);
        return subscriptions;
    }

    private void RemoveEmptyConnection(
        string connectionId,
        ConnectionSubscriptions subscriptions)
    {
        if (subscriptions.Groups.Count == 0 && subscriptions.Games.Count == 0)
        {
            _connections.Remove(connectionId);
        }
    }

    private Task SendToConnectionsAsync(
        IEnumerable<string> connectionIds,
        string eventName,
        RealtimeResourceChanged change,
        CancellationToken cancellationToken)
    {
        var sends = connectionIds
            .Select(connectionId => hubContext.Clients.Client(connectionId).SendAsync(
                eventName,
                change,
                cancellationToken))
            .ToArray();
        return sends.Length == 0 ? Task.CompletedTask : Task.WhenAll(sends);
    }

    private static string GroupName(Guid groupId) => $"group:{groupId:N}";

    private static string GameName(Guid groupId, Guid gameId) =>
        $"game:{groupId:N}:{gameId:N}";

    private sealed class ConnectionSubscriptions(Guid accountId)
    {
        public Guid AccountId { get; } = accountId;
        public HashSet<Guid> Groups { get; } = [];
        public HashSet<GameSubscription> Games { get; } = [];
    }

    private sealed record GameSubscription(Guid GroupId, Guid GameId);
}
