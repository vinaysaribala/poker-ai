using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.Logging.Abstractions;
using Poker.Api.Realtime;
using Poker.Application.Authorization;
using Poker.Application.Games;

namespace Poker.Api.IntegrationTests;

public sealed class RealtimeSubscriptionCoordinatorTests
{
    [Fact]
    public async Task TargetedAccessChangeEvictsCachedGameEvenWhenVisibilitySnapshotsMissIt()
    {
        var clients = new TestHubClients();
        var groupId = Guid.NewGuid();
        var gameId = Guid.NewGuid();
        var accountId = Guid.NewGuid();
        var observerId = Guid.NewGuid();
        var access = new PlayerAccess(gameId) { Participates = false };
        var coordinator = new RealtimeSubscriptionCoordinator(
            new TestHubContext(clients, new TestGroupManager()),
            access,
            NullLogger<RealtimeSubscriptionCoordinator>.Instance);
        var ct = CancellationToken.None;
        Assert.True(await coordinator.SubscribeGroupAsync(
            "player", groupId, _ => Task.FromResult<Guid?>(accountId), () => { }, ct));
        Assert.True(await coordinator.SubscribeGroupAsync(
            "observer", groupId, _ => Task.FromResult<Guid?>(observerId), () => { }, ct));

        access.Participates = true;
        Assert.True((await access.ReadAsync(groupId, [accountId], ct))[accountId].CanReadGame(gameId));
        access.Participates = false;
        await coordinator.PublishAsync(
            new RealtimeResourceChanged(Guid.NewGuid(), groupId, "game", gameId, 1, 1), ct);
        Assert.Empty(clients.Messages);

        await coordinator.PublishAsync(
            new RealtimeResourceChanged(Guid.NewGuid(), groupId, "membership", accountId, 2, 0), ct);
        Assert.Equal(("player", "AccessChanged"), Assert.Single(clients.Messages));
    }

    [Fact]
    public async Task TargetedAccessChangePreservesIndependentGroupReadAccess()
    {
        var clients = new TestHubClients();
        var groupId = Guid.NewGuid();
        var accountId = Guid.NewGuid();
        var coordinator = new RealtimeSubscriptionCoordinator(
            new TestHubContext(clients, new TestGroupManager()),
            new FullAccess(),
            NullLogger<RealtimeSubscriptionCoordinator>.Instance);
        var ct = CancellationToken.None;
        Assert.True(await coordinator.SubscribeGroupAsync(
            "manager", groupId, _ => Task.FromResult<Guid?>(accountId), () => { }, ct));

        await coordinator.PublishAsync(
            new RealtimeResourceChanged(Guid.NewGuid(), groupId, "membership", accountId, 1, 0), ct);

        Assert.Equal(("manager", "GroupChanged"), Assert.Single(clients.Messages));
    }

    [Fact]
    public async Task PublishAndReconnectWaitForParticipantRemoval()
    {
        var clients = new TestHubClients();
        var groupId = Guid.NewGuid();
        var gameId = Guid.NewGuid();
        var accountId = Guid.NewGuid();
        var access = new PlayerAccess(gameId);
        var coordinator = new RealtimeSubscriptionCoordinator(
            new TestHubContext(clients, new TestGroupManager()),
            access,
            NullLogger<RealtimeSubscriptionCoordinator>.Instance);
        var ct = CancellationToken.None;
        Assert.True(await coordinator.SubscribeGroupAsync(
            "player", groupId, _ => Task.FromResult<Guid?>(accountId), () => { }, ct));
        var commit = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var removing = coordinator.ExecuteParticipantRemovalAsync(async _ =>
        {
            await commit.Task;
            access.Participates = false;
            return new GameResult<GameView>(GameCommandStatus.Succeeded);
        }, ct);
        var delivery = coordinator.PublishAsync(
            new RealtimeResourceChanged(Guid.NewGuid(), groupId, "game", gameId, 1, 1), ct);
        var reconnect = coordinator.SubscribeGameAsync(
            "new", groupId, gameId, _ => Task.FromResult<Guid?>(access.Participates ? accountId : null), () => { }, ct);
        Assert.False(delivery.IsCompleted);
        Assert.False(reconnect.IsCompleted);
        commit.SetResult();
        await removing;
        await delivery;
        Assert.False(await reconnect);
        Assert.Equal(("player", "AccessChanged"), Assert.Single(clients.Messages));
    }

    internal sealed class PlayerAccess(Guid gameId) : IRealtimeDeliveryAccess
    {
        public bool Participates { get; set; } = true;

        public Task<IReadOnlyDictionary<Guid, RealtimeVisibility>> ReadAsync(
            Guid groupId, Guid[] accountIds, CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyDictionary<Guid, RealtimeVisibility>>(accountIds.ToDictionary(
                id => id, _ => new RealtimeVisibility(false,
                    Participates ? new HashSet<Guid> { gameId } : new HashSet<Guid>())));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task AccessChangeEvictsEverySessionEvenWhenTransportCleanupFails(bool failRemoval)
    {
        var clients = new TestHubClients();
        var groups = new TestGroupManager();
        var coordinator = new RealtimeSubscriptionCoordinator(
            new TestHubContext(clients, groups),
            new FullAccess(),
            NullLogger<RealtimeSubscriptionCoordinator>.Instance);
        var groupId = Guid.NewGuid();
        var gameId = Guid.NewGuid();
        var accountId = Guid.NewGuid();
        var observerId = Guid.NewGuid();
        var aborted = new List<string>();

        foreach (var connectionId in new[] { "first", "second", "observer" })
        {
            var userId = connectionId == "observer" ? observerId : accountId;
            Assert.True(await coordinator.SubscribeGroupAsync(
                connectionId, groupId, _ => Task.FromResult<Guid?>(userId), () => aborted.Add(connectionId), CancellationToken.None));
            Assert.True(await coordinator.SubscribeGameAsync(
                connectionId, groupId, gameId, _ => Task.FromResult<Guid?>(userId), () => aborted.Add(connectionId), CancellationToken.None));
        }

        groups.FailFirstRemoval = failRemoval;
        clients.FailFirstAccessChange = !failRemoval;
        var status = await coordinator.ExecuteAccessChangeAsync(
            groupId, accountId, _ => Task.FromResult(MembershipCommandStatus.Succeeded), CancellationToken.None);
        Assert.Equal(MembershipCommandStatus.Succeeded, status);
        Assert.Contains(("second", "AccessChanged"), clients.Messages);
        Assert.Equal(failRemoval ? Array.Empty<string>() : ["first"], aborted);
        Assert.Equal(4, groups.Removals.Count);

        await coordinator.PublishAsync(
            new RealtimeResourceChanged(Guid.NewGuid(), groupId, "game", gameId, 1, 1),
            CancellationToken.None);
        Assert.DoesNotContain(clients.Messages, message =>
            (message.Connection == "first" || message.Connection == "second")
            && (message.Method == "GroupChanged" || message.Method == "GameChanged"));
        Assert.Contains(("observer", "GroupChanged"), clients.Messages);
        Assert.Contains(("observer", "GameChanged"), clients.Messages);
    }

    [Fact]
    public async Task TargetedAccessChangeAbortsConnectionWhenNotificationFails()
    {
        var clients = new TestHubClients { FailFirstAccessChange = true };
        var coordinator = new RealtimeSubscriptionCoordinator(
            new TestHubContext(clients, new TestGroupManager()),
            new PlayerAccess(Guid.NewGuid()),
            NullLogger<RealtimeSubscriptionCoordinator>.Instance);
        var groupId = Guid.NewGuid();
        var accountId = Guid.NewGuid();
        var aborted = false;
        var ct = CancellationToken.None;
        Assert.True(await coordinator.SubscribeGroupAsync(
            "player", groupId, _ => Task.FromResult<Guid?>(accountId), () => aborted = true, ct));

        await coordinator.PublishAsync(
            new RealtimeResourceChanged(Guid.NewGuid(), groupId, "membership", accountId, 1, 0), ct);

        Assert.True(aborted);
        Assert.Empty(clients.Messages);
    }

    [Fact]
    public async Task FailedNotificationAndAbortRemainPendingUntilRetried()
    {
        var clients = new TestHubClients { FailFirstAccessChange = true };
        var groupId = Guid.NewGuid();
        var accountId = Guid.NewGuid();
        var coordinator = new RealtimeSubscriptionCoordinator(
            new TestHubContext(clients, new TestGroupManager()),
            new PlayerAccess(Guid.NewGuid()),
            NullLogger<RealtimeSubscriptionCoordinator>.Instance);
        var ct = CancellationToken.None;
        Assert.True(await coordinator.SubscribeGroupAsync(
            "player", groupId, _ => Task.FromResult<Guid?>(accountId),
            () => throw new InvalidOperationException("Synthetic abort failure."), ct));
        var change = new RealtimeResourceChanged(Guid.NewGuid(), groupId, "membership", accountId, 1, 0);

        await Assert.ThrowsAsync<AggregateException>(() => coordinator.PublishAsync(change, ct));
        Assert.False(await coordinator.SubscribeGroupAsync(
            "player", groupId, _ => Task.FromResult<Guid?>(accountId), () => { }, ct));
        Assert.False(await coordinator.SubscribeGameAsync(
            "player", groupId, Guid.NewGuid(), _ => Task.FromResult<Guid?>(accountId), () => { }, ct));
        await coordinator.PublishAsync(change, ct);

        Assert.Equal(("player", "AccessChanged"), Assert.Single(clients.Messages));
    }

    private sealed class FullAccess : IRealtimeDeliveryAccess
    {
        public Task<IReadOnlyDictionary<Guid, RealtimeVisibility>> ReadAsync(
            Guid groupId, Guid[] accountIds, CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyDictionary<Guid, RealtimeVisibility>>(accountIds.ToDictionary(
                id => id, _ => new RealtimeVisibility(true, new HashSet<Guid>())));
    }

    internal sealed class TestHubContext(TestHubClients clients, TestGroupManager groups) : IHubContext<GameRealtimeHub>
    {
        public IHubClients Clients => clients;
        public IGroupManager Groups => groups;
    }

    internal sealed class TestGroupManager : IGroupManager
    {
        public bool FailFirstRemoval { get; set; }
        public List<(string Connection, string Group)> Removals { get; } = [];

        public Task AddToGroupAsync(string connectionId, string groupName, CancellationToken cancellationToken = default) =>
            Task.CompletedTask;

        public Task RemoveFromGroupAsync(string connectionId, string groupName, CancellationToken cancellationToken = default)
        {
            Removals.Add((connectionId, groupName));
            if (FailFirstRemoval)
            {
                FailFirstRemoval = false;
                throw new InvalidOperationException("Synthetic removal failure.");
            }

            return Task.CompletedTask;
        }
    }

    internal sealed class TestHubClients : IHubClients
    {
        private int _failAccessChanges;
        private int _accessChangeAttempts;

        public bool FailFirstAccessChange { get; set; }
        public bool FailAccessChanges
        {
            get => Volatile.Read(ref _failAccessChanges) != 0;
            set => Volatile.Write(ref _failAccessChanges, value ? 1 : 0);
        }
        public int AccessChangeAttempts => Volatile.Read(ref _accessChangeAttempts);
        public List<(string Connection, string Method)> Messages { get; } = [];
        public IClientProxy All => throw new NotSupportedException();
        public IClientProxy AllExcept(IReadOnlyList<string> excludedConnectionIds) => throw new NotSupportedException();
        public IClientProxy Client(string connectionId) => new TestProxy(this, connectionId);
        public IClientProxy Clients(IReadOnlyList<string> connectionIds) => throw new NotSupportedException();
        public IClientProxy Group(string groupName) => throw new NotSupportedException();
        public IClientProxy GroupExcept(string groupName, IReadOnlyList<string> excludedConnectionIds) => throw new NotSupportedException();
        public IClientProxy Groups(IReadOnlyList<string> groupNames) => throw new NotSupportedException();
        public IClientProxy User(string userId) => throw new NotSupportedException();
        public IClientProxy Users(IReadOnlyList<string> userIds) => throw new NotSupportedException();

        private sealed class TestProxy(TestHubClients owner, string connectionId) : IClientProxy
        {
            public Task SendCoreAsync(string method, object?[] args, CancellationToken cancellationToken = default)
            {
                if (method == "AccessChanged")
                {
                    Interlocked.Increment(ref owner._accessChangeAttempts);
                    if (owner.FailAccessChanges)
                    {
                        throw new InvalidOperationException("Synthetic notification failure.");
                    }
                }
                if (method == "AccessChanged" && owner.FailFirstAccessChange)
                {
                    owner.FailFirstAccessChange = false;
                    throw new InvalidOperationException("Synthetic notification failure.");
                }

                owner.Messages.Add((connectionId, method));
                return Task.CompletedTask;
            }
        }
    }
}
