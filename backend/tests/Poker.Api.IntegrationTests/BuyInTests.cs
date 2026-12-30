using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Http.Connections;
using Microsoft.AspNetCore.SignalR.Client;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Poker.Api.Realtime;
using Poker.Application.Financial;
using Poker.Application.Games;
using Poker.Domain.Authorization;
using Poker.Domain.Financial;
using Poker.Infrastructure.Persistence;
using Poker.Infrastructure.Persistence.Entities;

namespace Poker.Api.IntegrationTests;

public class BuyInRulesTests
{
    [Fact]
    public void ExactHalfUnitsAndInclusiveBoundaries()
    {
        Assert.Equal("5.005", BuyInRules.Calculate(1, 1001, 200, 0, null).Amount);
        Assert.Equal(100, BuyInRules.Calculate(1, 1000, 200, 1900, 20).Points);
        Assert.Equal(10_000_000, BuyInRules.Price("100000.00", 1_000_000, 200_000));
        Assert.Equal(1_000_000_000, BuyInRules.Calculate(2000, 10_000_000, 1_000_000, 99_000_000_000, null).Points);
        Assert.Throws<BuyInValidationException>(() => BuyInRules.Calculate(1, 1, 2, 200_000, null));
        Assert.Throws<BuyInValidationException>(() => BuyInRules.Calculate(2, 1000, 200, 1900, 20));
        foreach (var invalid in new[] { -1, 0, 2001 })
            Assert.Throws<BuyInValidationException>(() => BuyInRules.Calculate(invalid, 1, 2, 0, null));
        foreach (var invalid in new[] { "0", "-1", "1.001", "100000.01", "1e2", "1,000" })
            Assert.Throws<BuyInValidationException>(() => BuyInRules.Price(invalid, 200, null));
        foreach (var invalid in new[] { 0, -2, 199, 1_000_002 })
            Assert.Throws<BuyInValidationException>(() => BuyInRules.Price("1", invalid, null));
        Assert.Throws<BuyInValidationException>(() => BuyInRules.Price("1", 200, 200001));
    }
}

public sealed partial class FinancialCommandEndToEndTests
{
    private string BuyInPath => $"/api/v1/groups/{_groupId}/games/{_gameId}/buy-ins";

    private HttpClient BuyInClient()
    {
        var client = _factory!.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", CreateToken());
        return client;
    }

    private HttpRequestMessage PurchaseRequest(string key, int halves, long version)
    {
        var message = new HttpRequestMessage(HttpMethod.Post, BuyInPath)
        {
            Content = JsonContent.Create(new BuyInRequest(_participantId, halves, version)),
        };
        message.Headers.Add("Idempotency-Key", key);
        return message;
    }

    [Fact]
    public async Task BuyInLostHttpResponseProducesOneDurableEffectAndOneRealtimeRefresh()
    {
        using var client = BuyInClient();
        using var observer = BuyInClient();
        await using var realtime = new HubConnectionBuilder()
            .WithUrl(new Uri(observer.BaseAddress!, "/hubs/realtime"), options =>
            {
                options.Transports = HttpTransportType.WebSockets;
                options.AccessTokenProvider = () => Task.FromResult<string?>(CreateToken());
            }).Build();
        var received = new TaskCompletionSource<RealtimeResourceChanged>(TaskCreationOptions.RunContinuationsAsynchronously);
        realtime.On<RealtimeResourceChanged>("GroupChanged", change => { received.TrySetResult(change); });
        await realtime.StartAsync();
        Assert.True(await realtime.InvokeAsync<bool>("SubscribeGroup", _groupId));
        using var first = PurchaseRequest("lost-buy-in", 1, 1);
        first.Headers.Add("X-Test-Lose-Response", "yes");
        var pending = client.SendAsync(first);
        await _control.Committed.Task.WaitAsync(Timeout);
        await using var scope = _factory!.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PokerDbContext>();
        var entry = await db.FinancialEntries.AsNoTracking().SingleAsync();
        var original = await db.RealtimeOutbox.AsNoTracking().SingleAsync();
        Assert.False(pending.IsCompleted);
        _control.AbortResponse.TrySetResult();
        await Assert.ThrowsAsync<HttpRequestException>(async () => await pending.WaitAsync(Timeout));
        using var retry = PurchaseRequest("lost-buy-in", 1, 1);
        using var response = await client.SendAsync(retry);
        response.EnsureSuccessStatusCode();
        var receipt = await response.Content.ReadFromJsonAsync<BuyInReceipt>();
        Assert.Equal(entry.Id, receipt!.EntryId);
        Assert.Equal("5.00", receipt.Amount);
        Assert.Equal(100, receipt.Points);
        Assert.Equal(2, receipt.Version);
        Assert.Equal(1, await db.FinancialEntries.CountAsync());
        Assert.Equal(1, await db.FinancialCommands.CountAsync());
        Assert.Equal(1, await db.AuditEvents.CountAsync());
        Assert.Equal(original.Id, (await db.RealtimeOutbox.SingleAsync()).Id);
        var dispatcher = _factory.Services.GetRequiredService<RealtimeOutboxDispatcher>();
        await dispatcher.StartAsync(CancellationToken.None);
        try
        {
            var change = await received.Task.WaitAsync(Timeout);
            Assert.Equal(original.Id, change.EventId);
            Assert.Equal(_gameId, change.ResourceId);
            var ledger = await observer.GetFromJsonAsync<BuyInLedger>(BuyInPath);
            Assert.Equal(change.ResourceVersion, ledger!.Version);
            Assert.Equal(100, Assert.Single(ledger.Totals).Points);
            await WaitForOutboxToDrainAsync();
        }
        finally
        {
            await dispatcher.StopAsync(CancellationToken.None);
        }
    }

    [Fact]
    public async Task BuyInSettingsLockAndCapRejectExcessWithoutAdvancingVersion()
    {
        using var client = BuyInClient();
        var path = BuyInPath + "/settings";
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PutAsJsonAsync(path, new BuyInSettings("1", 3, 20, 1))).StatusCode);
        (await client.PutAsJsonAsync(path, new BuyInSettings("10.01", 200, 20, 1))).EnsureSuccessStatusCode();
        using var initial = PurchaseRequest("initial", 19, 2);
        (await client.SendAsync(initial)).EnsureSuccessStatusCode();
        using var over = PurchaseRequest("too-many", 2, 3);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.SendAsync(over)).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await client.PutAsJsonAsync(path, new BuyInSettings("1", 2, null, 3))).StatusCode);
        using var last = PurchaseRequest("last", 1, 3);
        (await client.SendAsync(last)).EnsureSuccessStatusCode();
        using var changed = PurchaseRequest("last", 2, 3);
        Assert.Equal(HttpStatusCode.Conflict, (await client.SendAsync(changed)).StatusCode);
        var ledger = await client.GetFromJsonAsync<BuyInLedger>(BuyInPath);
        Assert.Equal(4, ledger!.Version);
        Assert.False(ledger.CanConfigure);
        Assert.Equal(new BuyInTotal(_participantId, 20, 2000, "100.10"), Assert.Single(ledger.Totals));
        await using var scope = _factory!.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PokerDbContext>();
        Assert.Equal(2, await db.FinancialEntries.CountAsync(e => e.HasHalfMinorUnit));
        Assert.Equal(2, await db.FinancialCommands.CountAsync());
        Assert.Equal(3, await db.RealtimeOutbox.CountAsync());
    }

    [Fact]
    public async Task ParticipatingPlayerReadsGameLedgersButCannotPurchaseInAnyLegacyMode()
    {
        await using var scope = _factory!.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PokerDbContext>();
        var account = new UserAccountEntity { Id = Guid.NewGuid(), Issuer = Issuer, Subject = "led01-player" };
        var profile = new ProfileEntity
        {
            Id = Guid.NewGuid(),
            GroupId = _groupId,
            AccountId = account.Id,
            DisplayName = "Synthetic player",
            Version = 1,
        };
        var self = new GameParticipantEntity
        {
            Id = Guid.NewGuid(),
            GroupId = _groupId,
            GameId = _gameId,
            ProfileId = profile.Id,
            JoinOrder = 2,
        };
        db.AddRange(account, profile, new MembershipEntity
        {
            Id = Guid.NewGuid(),
            GroupId = _groupId,
            AccountId = account.Id,
            Role = GroupRole.Player,
        });
        await db.SaveChangesAsync();
        using var client = BuyInClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", CreateToken(account.Subject));
        var games = $"/api/v1/groups/{_groupId}/games";
        var detail = $"{games}/{_gameId}";
        Assert.Empty((await client.GetFromJsonAsync<GameView[]>(games))!);
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync(detail)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync(BuyInPath)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync(ReturnPath)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync(ExpensePath)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync(ReversalPath)).StatusCode);

        db.Add(self);
        await db.SaveChangesAsync();
        var listed = Assert.Single((await client.GetFromJsonAsync<GameView[]>(games))!);
        Assert.Equal(2, listed.Participants.Count);
        Assert.Contains(listed.Participants, participant => participant.Id == self.Id && participant.ProfileId == profile.Id);
        Assert.Equal(2, (await client.GetFromJsonAsync<GameView>(detail))!.Participants.Count);
        var ledger = await client.GetFromJsonAsync<BuyInLedger>(BuyInPath);
        Assert.Equal(2, ledger!.Totals.Count);
        Assert.False(ledger.CanRecord);
        Assert.False(ledger.CanConfigure);
        Assert.Equal(2, (await client.GetFromJsonAsync<ReturnLedger>(ReturnPath))!.Totals.Count);
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync(ExpensePath)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync(ReversalPath)).StatusCode);
        var group = await db.Groups.SingleAsync();
        foreach (var mode in new[] { PlayerEntryMode.OrganizerOnly, PlayerEntryMode.ApprovalRequired, PlayerEntryMode.Direct })
        {
            group.PlayerEntryMode = mode;
            await db.SaveChangesAsync();
            using var other = PurchaseRequest("other", 1, 1);
            Assert.Equal(HttpStatusCode.Forbidden, (await client.SendAsync(other)).StatusCode);
            using var mine = PurchaseRequest("mine", 1, 1);
            mine.Content = JsonContent.Create(new BuyInRequest(self.Id, 1, 1));
            Assert.Equal(HttpStatusCode.Forbidden, (await client.SendAsync(mine)).StatusCode);
        }
        Assert.Empty(await db.FinancialEntries.ToArrayAsync());
        using var owner = BuyInClient();
        using var ownerPurchase = PurchaseRequest("owner", 1, 1);
        ownerPurchase.Content = JsonContent.Create(new BuyInRequest(self.Id, 1, 1));
        Assert.Equal(HttpStatusCode.OK, (await owner.SendAsync(ownerPurchase)).StatusCode);
        Assert.Equal(2, (await owner.GetFromJsonAsync<GameView>(detail))!.Participants.Count);
        var membership = await db.Memberships.SingleAsync(m => m.AccountId == account.Id);
        membership.Role = GroupRole.Organizer;
        await db.SaveChangesAsync();
        Assert.Equal(2, (await client.GetFromJsonAsync<GameView>(detail))!.Participants.Count);
        using var end = await owner.PostAsJsonAsync($"/api/v1/groups/{_groupId}/games/{_gameId}/transitions",
            new { operation = "end", expectedVersion = 2 });
        Assert.Equal(HttpStatusCode.BadRequest, end.StatusCode);
        Assert.Contains("settlement", await end.Content.ReadAsStringAsync());
        var active = await db.Games.AsNoTracking().SingleAsync(game => game.Id == _gameId);
        Assert.Equal(GameState.Active, active.State);
        Assert.Null(active.EndedAt);
        Assert.Equal(2, active.RowVersion);
        using var removal = await owner.DeleteAsync($"/api/v1/groups/{_groupId}/games/{_gameId}/participants/{self.Id}?expectedVersion=2");
        Assert.Equal(HttpStatusCode.Conflict, removal.StatusCode);
    }

    [Fact]
    public async Task BuyInRejectsFractionalAndOutOfRangeWireQuantitiesAndPreservesExactInr()
    {
        await using var scope = _factory!.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PokerDbContext>();
        var game = await db.Games.SingleAsync();
        game.CurrencyCode = "INR";
        game.BuyInAmount = 0.01m;
        game.PointsPerBuyIn = 2;
        await db.SaveChangesAsync();
        using var client = BuyInClient();
        foreach (var value in new[] { 0.5m, 0m, -1m, 2_147_483_648m })
        {
            using var invalid = PurchaseRequest("invalid", 1, game.RowVersion);
            invalid.Content = JsonContent.Create(new { participantId = _participantId, halves = value, expectedVersion = game.RowVersion });
            Assert.Equal(HttpStatusCode.BadRequest, (await client.SendAsync(invalid)).StatusCode);
        }
        using var purchase = PurchaseRequest("inr-half", 1, game.RowVersion);
        using var response = await client.SendAsync(purchase);
        response.EnsureSuccessStatusCode();
        var receipt = await response.Content.ReadFromJsonAsync<BuyInReceipt>();
        Assert.Equal("INR", receipt!.Currency);
        Assert.Equal("0.005", receipt.Amount);
        Assert.Equal(1, receipt.Points);
        var row = await db.FinancialEntries.SingleAsync();
        Assert.Equal(0m, row.MinorUnitAmount);
        Assert.True(row.HasHalfMinorUnit);
        Assert.Equal(1, await db.FinancialCommands.CountAsync());
    }

    [Fact]
    public async Task BuyInConcurrentAndInvalidRequests()
    {
        using var client = BuyInClient();
        using var invalid = PurchaseRequest("overflow", 2001, 1);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.SendAsync(invalid)).StatusCode);
        using var a = PurchaseRequest("a", 2, 1);
        using var b = PurchaseRequest("b", 1, 1);
        var responses = await Task.WhenAll(client.SendAsync(a), client.SendAsync(b));
        Assert.Single(responses, r => r.StatusCode == HttpStatusCode.OK);
        Assert.Single(responses, r => r.StatusCode == HttpStatusCode.Conflict);
        Assert.Equal(2, (await client.GetFromJsonAsync<BuyInLedger>(BuyInPath))!.Version);
    }
}
