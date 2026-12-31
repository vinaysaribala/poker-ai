using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Poker.Application.Financial;
using Poker.Domain.Authorization;
using Poker.Domain.Financial;
using Poker.Infrastructure.Persistence;
using Poker.Infrastructure.Persistence.Entities;

namespace Poker.Api.IntegrationTests;

public class ReturnRulesTests
{
    [Fact]
    public void ConvertsExactBuyInUnitsAndMarksRepeatingDisplaysApproximate()
    {
        var exact = ReturnRules.Resolve(null, "1.185", 200, 0);
        Assert.Equal(237, exact.Points);
        Assert.Equal("1.185", exact.BuyInUnits);
        Assert.False(exact.IsApproximate);

        var approximate = ReturnRules.Resolve(100, null, 300, 0);
        Assert.Equal("0.3333", approximate.BuyInUnits);
        Assert.True(approximate.IsApproximate);
    }

    [Fact]
    public void RequiresExplicitWholePointsAndEnforcesInclusiveLimits()
    {
        Assert.Equal(0, ReturnRules.Resolve(0, null, 200, 0).Points);
        Assert.Equal(ReturnRules.MaxReturnedPoints,
            ReturnRules.Resolve(ReturnRules.MaxReturnedPoints, null, 200, 0).Points);

        Assert.Throws<ReturnValidationException>(() => ReturnRules.Resolve(null, null, 200, 0));
        Assert.Throws<ReturnValidationException>(() => ReturnRules.Resolve(0, "0", 200, 0));
        Assert.Throws<ReturnValidationException>(() => ReturnRules.Resolve(-1, null, 200, 0));
        Assert.Throws<ReturnValidationException>(() =>
            ReturnRules.Resolve(ReturnRules.MaxReturnedPoints + 1, null, 200, 0));
        Assert.Throws<ReturnValidationException>(() => ReturnRules.Resolve(null, "0.3333", 300, 0));
        Assert.Throws<ReturnValidationException>(() => ReturnRules.Resolve(null, "1.002", 200, 0));
        Assert.Throws<ReturnValidationException>(() =>
            ReturnRules.Resolve(1, null, 200, ReturnRules.MaxReturnedPoints));
    }
}

public sealed partial class FinancialCommandEndToEndTests
{
    private string ReturnPath => $"/api/v1/groups/{_groupId}/games/{_gameId}/returns";

    private HttpRequestMessage ReturnMessage(string key, ReturnRequest request)
    {
        var message = new HttpRequestMessage(HttpMethod.Post, ReturnPath)
        {
            Content = JsonContent.Create(request),
        };
        message.Headers.Authorization = new AuthenticationHeaderValue("Bearer", CreateToken());
        message.Headers.Add("Idempotency-Key", key);
        return message;
    }

    [Theory]
    [InlineData("4.25", 850L, 1700L)]
    [InlineData("8.5", 1700L, 2550L)]
    public async Task ReturnsMayExceedPlayerAndGamePurchasesAndUseExactBuyInUnits(
        string secondReturnUnits, long secondReturnPoints, long totalReturnPoints)
    {
        using var client = BuyInClient();
        using var aliceBuyIn = PurchaseRequest("alice-buy-in", 4, 1);
        (await client.SendAsync(aliceBuyIn)).EnsureSuccessStatusCode();

        Guid secondParticipantId;
        await using (var scope = _factory!.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<PokerDbContext>();
            var profile = new ProfileEntity
            {
                Id = Guid.NewGuid(),
                GroupId = _groupId,
                DisplayName = "Synthetic second player",
                Version = 1,
            };
            var participant = new GameParticipantEntity
            {
                Id = Guid.NewGuid(),
                GroupId = _groupId,
                GameId = _gameId,
                ProfileId = profile.Id,
                JoinOrder = 2,
            };
            db.AddRange(profile, participant);
            await db.SaveChangesAsync();
            secondParticipantId = participant.Id;
        }

        using var bobBuyIn = new HttpRequestMessage(HttpMethod.Post, BuyInPath)
        {
            Content = JsonContent.Create(new BuyInRequest(secondParticipantId, 11, 2)),
        };
        bobBuyIn.Headers.Authorization = new AuthenticationHeaderValue("Bearer", CreateToken());
        bobBuyIn.Headers.Add("Idempotency-Key", "bob-buy-in");
        (await client.SendAsync(bobBuyIn)).EnsureSuccessStatusCode();

        using var aliceReturn = ReturnMessage(
            "alice-return",
            new ReturnRequest(_participantId, 850, null, 3, "Other"));
        using var aliceResponse = await client.SendAsync(aliceReturn);
        aliceResponse.EnsureSuccessStatusCode();
        var aliceReceipt = await aliceResponse.Content.ReadFromJsonAsync<ReturnReceipt>();
        Assert.Equal(850, aliceReceipt!.Points);
        Assert.Equal("4.25", aliceReceipt.BuyInUnits);
        Assert.False(aliceReceipt.IsApproximate);

        using var bobReturn = ReturnMessage(
            "bob-return",
            new ReturnRequest(secondParticipantId, null, secondReturnUnits, 4, "Other"));
        using var bobResponse = await client.SendAsync(bobReturn);
        bobResponse.EnsureSuccessStatusCode();
        var bobReceipt = await bobResponse.Content.ReadFromJsonAsync<ReturnReceipt>();
        Assert.Equal(secondReturnPoints, bobReceipt!.Points);

        var ledger = await client.GetFromJsonAsync<ReturnLedger>(ReturnPath);
        Assert.Equal(5, ledger!.Version);
        Assert.Equal(850, ledger.Totals.Single(total => total.ParticipantId == _participantId).Points);
        Assert.Equal(secondReturnPoints, ledger.Totals.Single(total => total.ParticipantId == secondParticipantId).Points);
        Assert.Equal(totalReturnPoints, ledger.Totals.Sum(total => total.Points));

        await using var verifyScope = _factory.Services.CreateAsyncScope();
        var verifyDb = verifyScope.ServiceProvider.GetRequiredService<PokerDbContext>();
        var entries = await verifyDb.FinancialEntries.AsNoTracking().ToArrayAsync();
        Assert.Equal(4, entries.Length);
        Assert.Equal(400, entries.Single(entry =>
            entry.EntryType == FinancialEntryType.BuyIn && entry.ParticipantId == _participantId).PointQuantity);
        Assert.Equal(1500, entries.Where(entry => entry.EntryType == FinancialEntryType.BuyIn)
            .Sum(entry => entry.PointQuantity));
        Assert.Equal(850, entries.Single(entry =>
            entry.EntryType == FinancialEntryType.Return && entry.ParticipantId == _participantId).PointQuantity);
        Assert.Equal(totalReturnPoints, entries.Where(entry => entry.EntryType == FinancialEntryType.Return)
            .Sum(entry => entry.PointQuantity));
        Assert.All(entries.Where(entry => entry.EntryType == FinancialEntryType.Return), entry =>
        {
            Assert.Equal(0m, entry.MinorUnitAmount);
            Assert.False(entry.HasHalfMinorUnit);
        });
        Assert.Equal(4, await verifyDb.FinancialCommands.CountAsync());
        Assert.Equal(4, await verifyDb.AuditEvents.CountAsync());
        Assert.Equal(4, await verifyDb.RealtimeOutbox.CountAsync());
    }

    [Fact]
    public async Task ExplicitZeroIsStoredAndSameKeyRetryReturnsOriginalResult()
    {
        using var client = BuyInClient();
        var missing = await client.GetFromJsonAsync<ReturnLedger>(ReturnPath);
        var missingTotal = Assert.Single(missing!.Totals);
        Assert.False(missingTotal.HasRecordedReturn);
        Assert.Equal(0, missingTotal.Points);

        using var first = ReturnMessage("zero-return", new ReturnRequest(_participantId, 0, null, 1, "Other"));
        using var firstResponse = await client.SendAsync(first);
        firstResponse.EnsureSuccessStatusCode();
        var original = await firstResponse.Content.ReadFromJsonAsync<ReturnReceipt>();

        using var retry = ReturnMessage("zero-return", new ReturnRequest(_participantId, 0, null, 1, "Other"));
        using var retryResponse = await client.SendAsync(retry);
        retryResponse.EnsureSuccessStatusCode();
        var repeated = await retryResponse.Content.ReadFromJsonAsync<ReturnReceipt>();
        Assert.Equal(original, repeated);

        var recorded = await client.GetFromJsonAsync<ReturnLedger>(ReturnPath);
        var recordedTotal = Assert.Single(recorded!.Totals);
        Assert.True(recordedTotal.HasRecordedReturn);
        Assert.Equal(0, recordedTotal.Points);

        await using var scope = _factory!.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PokerDbContext>();
        var entry = await db.FinancialEntries.SingleAsync();
        Assert.Equal(FinancialEntryType.Return, entry.EntryType);
        Assert.Equal(0, entry.PointQuantity);
        Assert.Single(await db.FinancialCommands.ToArrayAsync());
        Assert.Single(await db.AuditEvents.ToArrayAsync());
        Assert.Single(await db.RealtimeOutbox.ToArrayAsync());
        Assert.Equal(2, await db.Games.Where(game => game.Id == _gameId)
            .Select(game => game.RowVersion).SingleAsync());
    }

    [Fact]
    public async Task InvalidReturnInputsDoNotAdvanceVersionOrCreateFinancialEffects()
    {
        using var client = BuyInClient();
        var invalidRequests = new[]
        {
            new ReturnRequest(_participantId, null, null, 1, "Other"),
            new ReturnRequest(_participantId, 0, "0", 1, "Other"),
            new ReturnRequest(_participantId, -1, null, 1, "Other"),
            new ReturnRequest(_participantId, 100_000_000_001, null, 1, "Other"),
            new ReturnRequest(_participantId, null, "0.3333", 1, "Other"),
        };
        for (var index = 0; index < invalidRequests.Length; index++)
        {
            using var request = ReturnMessage("invalid-return-" + index, invalidRequests[index]);
            using var response = await client.SendAsync(request);
            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        }

        await using var scope = _factory!.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PokerDbContext>();
        Assert.Empty(await db.FinancialEntries.ToArrayAsync());
        Assert.Empty(await db.FinancialCommands.ToArrayAsync());
        Assert.Empty(await db.AuditEvents.ToArrayAsync());
        Assert.Empty(await db.RealtimeOutbox.ToArrayAsync());
        Assert.Equal(1, await db.Games.Where(game => game.Id == _gameId)
            .Select(game => game.RowVersion).SingleAsync());
    }

    [Fact]
    public async Task ReturnLimitIsInclusiveAndCumulativeWithoutUsingIssuedPointsAsACap()
    {
        using var client = BuyInClient();
        using var maximum = ReturnMessage(
            "maximum-return",
            new ReturnRequest(_participantId, ReturnRules.MaxReturnedPoints, null, 1, "Other"));
        using var maximumResponse = await client.SendAsync(maximum);
        maximumResponse.EnsureSuccessStatusCode();

        using var excess = ReturnMessage(
            "over-maximum-return",
            new ReturnRequest(_participantId, 1, null, 2, "Other"));
        using var excessResponse = await client.SendAsync(excess);
        Assert.Equal(HttpStatusCode.BadRequest, excessResponse.StatusCode);

        await using var scope = _factory!.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PokerDbContext>();
        Assert.Single(await db.FinancialEntries.ToArrayAsync());
        Assert.Equal(2, await db.Games.Where(game => game.Id == _gameId)
            .Select(game => game.RowVersion).SingleAsync());
    }

    [Fact]
    public async Task UnreconciledReturnCannotFinalizeTheGame()
    {
        await using (var setupScope = _factory!.Services.CreateAsyncScope())
        {
            var setupDb = setupScope.ServiceProvider.GetRequiredService<PokerDbContext>();
            var profile = new ProfileEntity
            {
                Id = Guid.NewGuid(),
                GroupId = _groupId,
                DisplayName = "Synthetic second player",
                Version = 1,
            };
            setupDb.AddRange(profile, new GameParticipantEntity
            {
                Id = Guid.NewGuid(),
                GroupId = _groupId,
                GameId = _gameId,
                ProfileId = profile.Id,
                JoinOrder = 2,
            });
            await setupDb.SaveChangesAsync();
        }

        using var client = BuyInClient();
        using var request = ReturnMessage("unreconciled-return", new ReturnRequest(_participantId, 50, null, 1, "Other"));
        (await client.SendAsync(request)).EnsureSuccessStatusCode();

        using var finalize = await client.PostAsJsonAsync(
            $"/api/v1/groups/{_groupId}/games/{_gameId}/transitions",
            new { operation = "end", expectedVersion = 2 });
        Assert.Equal(HttpStatusCode.BadRequest, finalize.StatusCode);
        Assert.Contains("settlement", await finalize.Content.ReadAsStringAsync());

        await using var scope = _factory!.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PokerDbContext>();
        var game = await db.Games.AsNoTracking().SingleAsync(item => item.Id == _gameId);
        Assert.Equal(GameState.Active, game.State);
        Assert.Equal(2, game.RowVersion);
        Assert.Null(game.EndedAt);
    }

    [Fact]
    public async Task CompetingReturnsAcceptOnlyOneVersionAndPlayersCannotRecordReturns()
    {
        await using (var scope = _factory!.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<PokerDbContext>();
            var group = await db.Groups.SingleAsync(item => item.Id == _groupId);
            group.PlayerEntryMode = PlayerEntryMode.Direct;
            var account = new UserAccountEntity
            {
                Id = Guid.NewGuid(),
                Issuer = Issuer,
                Subject = "led02-player",
            };
            db.AddRange(account, new MembershipEntity
            {
                Id = Guid.NewGuid(),
                GroupId = _groupId,
                AccountId = account.Id,
                Role = GroupRole.Player,
            });
            await db.SaveChangesAsync();
        }

        using var player = BuyInClient();
        player.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", CreateToken("led02-player"));
        Assert.Equal(HttpStatusCode.NotFound, (await player.GetAsync(ReturnPath)).StatusCode);

        Guid ownParticipantId;
        await using (var scope = _factory!.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<PokerDbContext>();
            var profile = new ProfileEntity
            {
                Id = Guid.NewGuid(),
                GroupId = _groupId,
                AccountId = await db.UserAccounts.Where(account => account.Subject == "led02-player")
                    .Select(account => account.Id).SingleAsync(),
                DisplayName = "Synthetic return player",
                Version = 1,
            };
            var participant = new GameParticipantEntity
            {
                Id = Guid.NewGuid(),
                GroupId = _groupId,
                GameId = _gameId,
                ProfileId = profile.Id,
                JoinOrder = 2,
            };
            db.AddRange(profile, participant);
            await db.SaveChangesAsync();
            ownParticipantId = participant.Id;
        }
        Assert.Equal(2, (await player.GetFromJsonAsync<ReturnLedger>(ReturnPath))!.Totals.Count);

        using var forbidden = new HttpRequestMessage(HttpMethod.Post, ReturnPath)
        {
            Content = JsonContent.Create(new ReturnRequest(_participantId, 10, null, 1, "Other")),
        };
        forbidden.Headers.Authorization = new AuthenticationHeaderValue(
            "Bearer", CreateToken("led02-player"));
        forbidden.Headers.Add("Idempotency-Key", "other-player-return");
        using var forbiddenResponse = await player.SendAsync(forbidden);
        Assert.Equal(HttpStatusCode.Forbidden, forbiddenResponse.StatusCode);

        using var own = new HttpRequestMessage(HttpMethod.Post, ReturnPath)
        {
            Content = JsonContent.Create(new ReturnRequest(ownParticipantId, 10, null, 1, "Other")),
        };
        own.Headers.Authorization = new AuthenticationHeaderValue("Bearer", CreateToken("led02-player"));
        own.Headers.Add("Idempotency-Key", "own-player-return");
        using var ownResponse = await player.SendAsync(own);
        Assert.Equal(HttpStatusCode.Forbidden, ownResponse.StatusCode);

        using var owner = BuyInClient();
        using var first = ReturnMessage("competing-return-a", new ReturnRequest(_participantId, 1, null, 1, "Other"));
        using var second = ReturnMessage("competing-return-b", new ReturnRequest(_participantId, 2, null, 1, "Other"));
        var responses = await Task.WhenAll(owner.SendAsync(first), owner.SendAsync(second));
        Assert.Single(responses, response => response.StatusCode == HttpStatusCode.OK);
        Assert.Single(responses, response => response.StatusCode == HttpStatusCode.Conflict);
    }
}
