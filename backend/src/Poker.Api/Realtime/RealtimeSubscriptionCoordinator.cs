using Microsoft.AspNetCore.SignalR;
using Poker.Application.Authorization;
using Poker.Application.Games;

namespace Poker.Api.Realtime;

public sealed class RealtimeSubscriptionCoordinator(
    IHubContext<GameRealtimeHub> hubContext,
    IRealtimeDeliveryAccess deliveryAccess,
    ILogger<RealtimeSubscriptionCoordinator> logger) : IRealtimeSubscriptionCoordinator
{
    private readonly SemaphoreSlim _gate = new(1, 1);
    private readonly Dictionary<string, ConnectionSubscriptions> _connections = [];

    public async Task<bool> SubscribeGroupAsync(
        string connectionId,
        Guid groupId,
        Func<CancellationToken, Task<Guid?>> authorize,
        Action abortConnection,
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

            var subscriptions = GetOrCreate(connectionId, accountId.Value, abortConnection);
            if (subscriptions is null)
            {
                return false;
            }

            if (subscriptions.PendingEvictions.Contains(groupId))
            {
                return false;
            }

            if (!subscriptions.Groups.ContainsKey(groupId))
            {
                try
                {
                    var access = await deliveryAccess.ReadAsync(groupId, [accountId.Value], cancellationToken);
                    if (!access.TryGetValue(accountId.Value, out var visibility))
                    {
                        RemoveEmptyConnection(connectionId, subscriptions);
                        return false;
                    }
                    await hubContext.Groups.AddToGroupAsync(
                        connectionId,
                        GroupName(groupId),
                        cancellationToken);
                    subscriptions.Groups.Add(groupId, visibility);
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
        Action abortConnection,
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

            var subscriptions = GetOrCreate(connectionId, accountId.Value, abortConnection);
            if (subscriptions is null)
            {
                return false;
            }

            if (subscriptions.PendingEvictions.Contains(groupId))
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

            if (subscriptions.Groups.ContainsKey(groupId))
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

            await EvictAsync(groupId, accountId);
            return status;
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task<OwnershipTransferResult> ExecuteOwnershipTransferAsync(
        Guid groupId,
        Func<CancellationToken, Task<OwnershipTransferResult>> decide,
        CancellationToken cancellationToken)
    {
        await _gate.WaitAsync(cancellationToken);
        try
        {
            var result = await decide(cancellationToken);
            if (result.Status == MembershipCommandStatus.Succeeded
                && result.PreviousOwnerAccountId is Guid previousOwnerId)
                await EvictAsync(groupId, previousOwnerId);
            return result;
        }
        finally
        {
            _gate.Release();
        }
    }

    private async Task EvictAsync(Guid groupId, Guid accountId)
    {
        var failures = new List<Exception>();
        foreach (var (connectionId, subscriptions) in _connections
            .Where(item => item.Value.AccountId == accountId)
            .ToArray())
        {
            var hadGroup = subscriptions.Groups.ContainsKey(groupId);
            var games = subscriptions.Games
                .Where(item => item.GroupId == groupId)
                .ToArray();
            if (!hadGroup && games.Length == 0)
            {
                continue;
            }

            var aborted = false;
            try
            {
                await hubContext.Clients.Client(connectionId).SendAsync(
                    "AccessChanged", new RealtimeAccessChanged(groupId), CancellationToken.None);
            }
            catch (Exception exception)
            {
                logger.LogError(exception, "Realtime access-change notification failed; aborting the connection.");
                try
                {
                    subscriptions.AbortConnection();
                    aborted = true;
                }
                catch (Exception abortException)
                {
                    subscriptions.PendingEvictions.Add(groupId);
                    failures.Add(new AggregateException(exception, abortException));
                    continue;
                }
            }

            subscriptions.Groups.Remove(groupId);
            subscriptions.PendingEvictions.Remove(groupId);
            foreach (var game in games)
            {
                subscriptions.Games.Remove(game);
            }
            if (aborted)
            {
                _connections.Remove(connectionId);
            }
            else
            {
                RemoveEmptyConnection(connectionId, subscriptions);
            }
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
        }

        if (failures.Count > 0)
        {
            throw new AggregateException("Realtime access-change notification and connection abort failed.", failures);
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

    // Membership changes already use this same gate. A participant removal must
    // also serialize with subscription checks and sends, without holding a DB
    // transaction open over network I/O. The committed outbox event triggers eviction.
    public async Task<GameResult<GameView>> ExecuteParticipantRemovalAsync(
        Func<CancellationToken, Task<GameResult<GameView>>> remove,
        CancellationToken cancellationToken)
    {
        await _gate.WaitAsync(cancellationToken);
        try
        {
            return await remove(cancellationToken);
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task PublishAsync(
        RealtimeResourceChanged change,
        CancellationToken cancellationToken)
    {
        await _gate.WaitAsync(cancellationToken);
        try
        {
            var groupId = change.GroupId;
            var targets = _connections.Where(pair => pair.Value.Groups.ContainsKey(groupId)
                || pair.Value.Games.Any(game => game.GroupId == groupId))
                .ToLookup(pair => pair.Value.AccountId);
            if (targets.Count == 0) return;

            var access = await deliveryAccess.ReadAsync(
                groupId, targets.Select(target => target.Key).ToArray(), cancellationToken);
            var sends = new List<Task>();
            foreach (var sessions in targets)
            {
                if (!access.TryGetValue(sessions.Key, out var visibility)
                    || sessions.Any(pair => pair.Value.HasLostAccess(groupId, visibility)))
                {
                    await EvictAsync(groupId, sessions.Key);
                    continue;
                }

                // Targeted membership events also invalidate profile-based access.
                if (change.ResourceType == "membership" && change.ResourceId == sessions.Key
                    && !visibility.ReadGroupData)
                {
                    await EvictAsync(groupId, sessions.Key);
                    continue;
                }

                var deliver = change.ResourceType switch
                {
                    "game" => change.ResourceId is Guid id && visibility.CanReadGame(id),
                    "group" => change.ResourceId == groupId || visibility.ReadGroupData,
                    "membership" => change.ResourceId == sessions.Key || visibility.ReadGroupData,
                    _ => false,
                };

                // A global sequence exposes activity in unrelated games. Player
                // clients refresh via REST, with no group high-water mark.
                var payload = change with
                {
                    ResourceId = change.ResourceType == "membership" ? null : change.ResourceId,
                    GroupVersion = visibility.ReadGroupData ? change.GroupVersion : 0,
                };
                foreach (var (connectionId, subscriptions) in sessions)
                {
                    if (subscriptions.Groups.ContainsKey(groupId))
                    {
                        subscriptions.Groups[groupId] = visibility;
                        if (deliver)
                            sends.Add(hubContext.Clients.Client(connectionId).SendAsync(
                                "GroupChanged", payload, cancellationToken));
                    }

                    if (deliver && change.ResourceType == "game" && change.ResourceId is Guid gameId
                        && subscriptions.Games.Contains(new GameSubscription(groupId, gameId)))
                        sends.Add(hubContext.Clients.Client(connectionId).SendAsync(
                            "GameChanged", payload, cancellationToken));
                }
            }
            await Task.WhenAll(sends);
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

    private ConnectionSubscriptions? GetOrCreate(string connectionId, Guid accountId, Action abortConnection)
    {
        if (_connections.TryGetValue(connectionId, out var existing))
        {
            return existing.AccountId == accountId ? existing : null;
        }

        var subscriptions = new ConnectionSubscriptions(accountId, abortConnection);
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

    private static string GroupName(Guid groupId) => $"group:{groupId:N}";

    private static string GameName(Guid groupId, Guid gameId) =>
        $"game:{groupId:N}:{gameId:N}";

    private sealed class ConnectionSubscriptions(Guid accountId, Action abortConnection)
    {
        public Guid AccountId { get; } = accountId;
        public Action AbortConnection { get; } = abortConnection;
        public Dictionary<Guid, RealtimeVisibility> Groups { get; } = [];
        public HashSet<GameSubscription> Games { get; } = [];
        public HashSet<Guid> PendingEvictions { get; } = [];

        // A group subscription caches the full authorized game list, even when
        // the affected game is not currently selected.
        public bool HasLostAccess(Guid groupId, RealtimeVisibility current) =>
            PendingEvictions.Contains(groupId) || (!current.ReadGroupData &&
            ((Groups.TryGetValue(groupId, out var previous)
                && (previous.ReadGroupData || !previous.ParticipatingGames.IsSubsetOf(current.ParticipatingGames)))
                || Games.Any(game => game.GroupId == groupId && !current.CanReadGame(game.GameId))));
    }

    private sealed record GameSubscription(Guid GroupId, Guid GameId);
}
