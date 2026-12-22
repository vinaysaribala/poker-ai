using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.Logging.Abstractions;
using Poker.Api.Realtime;
using Poker.Application.Authorization;

namespace Poker.Api.IntegrationTests;

public sealed class RealtimeSubscriptionCoordinatorTests
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task AccessChangeEvictsEverySessionEvenWhenTransportCleanupFails(bool failRemoval)
    {
        var clients = new TestHubClients();
        var groups = new TestGroupManager();
        var coordinator = new RealtimeSubscriptionCoordinator(
            new TestHubContext(clients, groups),
            NullLogger<RealtimeSubscriptionCoordinator>.Instance);
        var groupId = Guid.NewGuid();
        var gameId = Guid.NewGuid();
        var accountId = Guid.NewGuid();
        var observerId = Guid.NewGuid();

        foreach (var connectionId in new[] { "first", "second", "observer" })
        {
            var userId = connectionId == "observer" ? observerId : accountId;
            Assert.True(await coordinator.SubscribeGroupAsync(
                connectionId, groupId, _ => Task.FromResult<Guid?>(userId), CancellationToken.None));
            Assert.True(await coordinator.SubscribeGameAsync(
                connectionId, groupId, gameId, _ => Task.FromResult<Guid?>(userId), CancellationToken.None));
        }

        groups.FailFirstRemoval = failRemoval;
        clients.FailFirstAccessChange = !failRemoval;
        var status = await coordinator.ExecuteAccessChangeAsync(
            groupId, accountId, _ => Task.FromResult(MembershipCommandStatus.Succeeded), CancellationToken.None);
        Assert.Equal(MembershipCommandStatus.Succeeded, status);
        Assert.Contains(("second", "AccessChanged"), clients.Messages);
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

    private sealed class TestHubContext(TestHubClients clients, TestGroupManager groups) : IHubContext<GameRealtimeHub>
    {
        public IHubClients Clients => clients;
        public IGroupManager Groups => groups;
    }

    private sealed class TestGroupManager : IGroupManager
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

    private sealed class TestHubClients : IHubClients
    {
        public bool FailFirstAccessChange { get; set; }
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
