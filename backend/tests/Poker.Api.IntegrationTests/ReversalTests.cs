using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Poker.Application.Financial;
using Poker.Infrastructure.Persistence;
using Poker.Infrastructure.Persistence.Entities;

namespace Poker.Api.IntegrationTests;

public sealed partial class FinancialCommandEndToEndTests
{
    private string ReversalPath => $"/api/v1/groups/{_groupId}/games/{_gameId}/reversals";

    [Fact]
    public async Task ReversesPurchaseAtomicallyAndSameKeyReplayReturnsOriginalResult()
    {
        using var client = BuyInClient();
        using var purchase = PurchaseRequest("reverse-purchase-original", 2, 1);
        using var purchaseResponse = await client.SendAsync(purchase);
        purchaseResponse.EnsureSuccessStatusCode();
        var receipt = await purchaseResponse.Content.ReadFromJsonAsync<BuyInReceipt>();

        using var reversalMessage = new HttpRequestMessage(HttpMethod.Post, ReversalPath)
        {
            Content = JsonContent.Create(new ReversalRequest(
                _participantId,
                receipt!.EntryId,
                2,
                "Incorrect purchase")),
        };
        reversalMessage.Headers.Authorization = new AuthenticationHeaderValue("Bearer", CreateToken());
        reversalMessage.Headers.Add("Idempotency-Key", "reverse-purchase-key");
        using var reversalResponse = await client.SendAsync(reversalMessage);
        reversalResponse.EnsureSuccessStatusCode();
        var original = await reversalResponse.Content.ReadFromJsonAsync<ReversalReceipt>();
        Assert.NotNull(original);

        using var differentKeyMessage = new HttpRequestMessage(HttpMethod.Post, ReversalPath)
        {
            Content = JsonContent.Create(new ReversalRequest(
                _participantId,
                receipt.EntryId,
                original.Version,
                "Different key")),
        };
        differentKeyMessage.Headers.Authorization = new AuthenticationHeaderValue("Bearer", CreateToken());
        differentKeyMessage.Headers.Add("Idempotency-Key", "different-reversal-key");
        using var differentKeyResponse = await client.SendAsync(differentKeyMessage);
        Assert.True(differentKeyResponse.StatusCode is HttpStatusCode.BadRequest or HttpStatusCode.Conflict);

        using var retryMessage = new HttpRequestMessage(HttpMethod.Post, ReversalPath)
        {
            Content = JsonContent.Create(new ReversalRequest(
                _participantId,
                receipt.EntryId,
                2,
                "Incorrect purchase")),
        };
        retryMessage.Headers.Authorization = new AuthenticationHeaderValue("Bearer", CreateToken());
        retryMessage.Headers.Add("Idempotency-Key", "reverse-purchase-key");
        using var retryResponse = await client.SendAsync(retryMessage);
        retryResponse.EnsureSuccessStatusCode();
        var repeated = await retryResponse.Content.ReadFromJsonAsync<ReversalReceipt>();
        Assert.NotNull(original);
        Assert.NotNull(repeated);
        Assert.Equal(original.OriginalEntryId, repeated.OriginalEntryId);
        Assert.Equal(original.ReversalEntryIds, repeated.ReversalEntryIds);
        Assert.Equal(original.Reason, repeated.Reason);
        Assert.Equal(original.Version, repeated.Version);

        var ledger = await client.GetFromJsonAsync<BuyInLedger>(BuyInPath);
        Assert.Equal(0, Assert.Single(ledger!.Totals).Halves);
        Assert.Equal(0, Assert.Single(ledger!.Totals).Points);

        await using var scope = _factory!.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PokerDbContext>();
        Assert.Single(await db.FinancialReversals.ToArrayAsync());
        Assert.Equal(2, await db.FinancialEntries.CountAsync());
        Assert.Equal(2, await db.FinancialCommands.CountAsync());
        Assert.Equal(2, await db.AuditEvents.CountAsync());
        Assert.Equal(2, await db.RealtimeOutbox.CountAsync());
        var reversalMarker = await db.FinancialEntries
            .SingleAsync(entry => entry.EntryType == FinancialEntryType.Reversal);
        Assert.Equal(0, reversalMarker.PointQuantity);
        Assert.Equal(0m, reversalMarker.MinorUnitAmount);
    }

    [Fact]
    public async Task ConcurrentReversalKeysCommitOneEffectAndLeaveNoReplayDiscrepancy()
    {
        using var client = BuyInClient();
        using var purchase = PurchaseRequest("race-purchase-original", 1, 1);
        using var purchaseResponse = await client.SendAsync(purchase);
        purchaseResponse.EnsureSuccessStatusCode();
        var receipt = await purchaseResponse.Content.ReadFromJsonAsync<BuyInReceipt>();

        var makeRequest = (string key, string reason) =>
        {
            var message = new HttpRequestMessage(HttpMethod.Post, ReversalPath)
            {
                Content = JsonContent.Create(new ReversalRequest(
                    _participantId, receipt!.EntryId, 2, reason)),
            };
            message.Headers.Authorization = new AuthenticationHeaderValue("Bearer", CreateToken());
            message.Headers.Add("Idempotency-Key", key);
            return message;
        };

        using var first = makeRequest("race-reversal-a", "First reason");
        using var second = makeRequest("race-reversal-b", "Second reason");
        var responses = await Task.WhenAll(client.SendAsync(first), client.SendAsync(second));
        using (responses[0])
        using (responses[1])
        {
            Assert.Contains(responses, response =>
                response.StatusCode == HttpStatusCode.OK);
            Assert.Contains(responses, response =>
                response.StatusCode is HttpStatusCode.Conflict or HttpStatusCode.NotFound);
        }

        await using var scope = _factory!.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PokerDbContext>();
        Assert.Single(await db.FinancialReversals.ToArrayAsync());
        Assert.Equal(2, await db.FinancialEntries.CountAsync());
        Assert.Equal(2, await db.FinancialCommands.CountAsync());
        Assert.Equal(2, await db.AuditEvents.CountAsync());
        Assert.Equal(2, await db.RealtimeOutbox.CountAsync());
    }

    [Fact]
    public async Task ReturnReversalIsReplaySafeAndRestoresMissingReturnState()
    {
        using var client = BuyInClient();
        using var purchase = PurchaseRequest("return-reversal-purchase", 2, 1);
        using var purchaseResponse = await client.SendAsync(purchase);
        purchaseResponse.EnsureSuccessStatusCode();

        using var returnMessage = new HttpRequestMessage(HttpMethod.Post,
            $"/api/v1/groups/{_groupId}/games/{_gameId}/returns")
        {
            Content = JsonContent.Create(new ReturnRequest(
                _participantId, 200, null, 2, "EarlyDeparture")),
        };
        returnMessage.Headers.Authorization = new AuthenticationHeaderValue("Bearer", CreateToken());
        returnMessage.Headers.Add("Idempotency-Key", "return-before-reversal");
        using var returnResponse = await client.SendAsync(returnMessage);
        returnResponse.EnsureSuccessStatusCode();
        var returnReceipt = await returnResponse.Content.ReadFromJsonAsync<ReturnReceipt>();

        using var reversalMessage = new HttpRequestMessage(HttpMethod.Post, ReversalPath)
        {
            Content = JsonContent.Create(new ReversalRequest(
                _participantId, returnReceipt!.EntryId, 3, "Incorrect return")),
        };
        reversalMessage.Headers.Authorization = new AuthenticationHeaderValue("Bearer", CreateToken());
        reversalMessage.Headers.Add("Idempotency-Key", "return-reversal-key");
        using var reversalResponse = await client.SendAsync(reversalMessage);
        reversalResponse.EnsureSuccessStatusCode();
        var reversal = await reversalResponse.Content.ReadFromJsonAsync<ReversalReceipt>();

        using var retryMessage = new HttpRequestMessage(HttpMethod.Post, ReversalPath)
        {
            Content = JsonContent.Create(new ReversalRequest(
                _participantId, returnReceipt.EntryId, 3, "Incorrect return")),
        };
        retryMessage.Headers.Authorization = new AuthenticationHeaderValue("Bearer", CreateToken());
        retryMessage.Headers.Add("Idempotency-Key", "return-reversal-key");
        using var retryResponse = await client.SendAsync(retryMessage);
        retryResponse.EnsureSuccessStatusCode();
        var repeated = await retryResponse.Content.ReadFromJsonAsync<ReversalReceipt>();
        Assert.NotNull(reversal);
        Assert.NotNull(repeated);
        Assert.Equal(reversal.OriginalEntryId, repeated.OriginalEntryId);
        Assert.Equal(reversal.ReversalEntryIds, repeated.ReversalEntryIds);
        Assert.Equal(reversal.Reason, repeated.Reason);
        Assert.Equal(reversal.Version, repeated.Version);

        await using var scope = _factory!.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PokerDbContext>();
        Assert.Equal(1, await db.FinancialReversals.CountAsync());
        var returnLedger = await client.GetFromJsonAsync<ReturnLedger>(
            $"/api/v1/groups/{_groupId}/games/{_gameId}/returns");
        Assert.False(returnLedger!.Totals.Single().HasRecordedReturn);
    }

    [Theory]
    [InlineData(200)]
    [InlineData(320)] // G04 A
    [InlineData(220)] // G04 B
    [InlineData(350)] // T12
    public async Task LinkedAdjustmentReversesWithReturnAndUnrelatedAdjustmentSurvives(int points)
    {
        await using var scope = _factory!.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PokerDbContext>();
        var returnEntry = new FinancialEntryEntity
        {
            Id = Guid.NewGuid(),
            GameId = _gameId,
            ParticipantId = _participantId,
            ActorAccountId = _ownerId,
            EntryType = FinancialEntryType.Return,
            PointQuantity = points,
            ReturnPurpose = ReturnPurpose.Other,
            IdempotencyKey = "linked-return-entry",
            RecordedAt = DateTimeOffset.UtcNow,
            CorrelationId = "linked-test",
        };
        var linkedAdjustment = new FinancialEntryEntity
        {
            Id = Guid.NewGuid(),
            GameId = _gameId,
            ParticipantId = _participantId,
            ActorAccountId = _ownerId,
            EntryType = FinancialEntryType.Adjustment,
            PointQuantity = -10,
            AdjustmentLinkage = AdjustmentLinkage.ReturnLinked,
            IdempotencyKey = "linked-adjustment-entry",
            RecordedAt = DateTimeOffset.UtcNow,
            CorrelationId = "linked-test",
        };
        var unrelatedAdjustment = new FinancialEntryEntity
        {
            Id = Guid.NewGuid(),
            GameId = _gameId,
            ParticipantId = _participantId,
            ActorAccountId = _ownerId,
            EntryType = FinancialEntryType.Adjustment,
            PointQuantity = 5,
            AdjustmentLinkage = AdjustmentLinkage.Independent,
            IdempotencyKey = "unrelated-adjustment-entry",
            RecordedAt = DateTimeOffset.UtcNow,
            CorrelationId = "unrelated-test",
        };
        db.FinancialEntries.AddRange(returnEntry, linkedAdjustment, unrelatedAdjustment);
        db.ReturnAdjustmentLinks.Add(new ReturnAdjustmentLinkEntity
        {
            GameId = _gameId,
            ReturnEntryId = returnEntry.Id,
            ReturnEntryType = FinancialEntryType.Return,
            AdjustmentEntryId = linkedAdjustment.Id,
            AdjustmentEntryType = FinancialEntryType.Adjustment,
        });
        await db.SaveChangesAsync();

        using var client = BuyInClient();
        using var reversalMessage = new HttpRequestMessage(HttpMethod.Post, ReversalPath)
        {
            Content = JsonContent.Create(new ReversalRequest(
                _participantId, returnEntry.Id, 1, "Rejoin: restore return")),
        };
        reversalMessage.Headers.Authorization = new AuthenticationHeaderValue("Bearer", CreateToken());
        reversalMessage.Headers.Add("Idempotency-Key", "linked-return-reversal");
        using var response = await client.SendAsync(reversalMessage);
        response.EnsureSuccessStatusCode();

        db.ChangeTracker.Clear();
        Assert.Equal(points, (await db.FinancialEntries.SingleAsync(e => e.Id == returnEntry.Id)).PointQuantity);
        Assert.Equal(2, await db.FinancialReversals.CountAsync());
        Assert.Contains(await db.FinancialReversals.Select(item => item.OriginalEntryId).ToArrayAsync(),
            id => id == returnEntry.Id);
        Assert.Contains(await db.FinancialReversals.Select(item => item.OriginalEntryId).ToArrayAsync(),
            id => id == linkedAdjustment.Id);
        Assert.DoesNotContain(await db.FinancialReversals.Select(item => item.OriginalEntryId).ToArrayAsync(),
            id => id == unrelatedAdjustment.Id);
    }

    [Theory]
    [InlineData(-20)]
    [InlineData(-5)]
    [InlineData(5)]
    [InlineData(76)] // G02 B
    [InlineData(74)] // G02 C
    [InlineData(50)] // G02 D
    public async Task T13DirectAdjustmentReversalPreservesOriginalAndUnrelatedEntry(int points)
    {
        await using var scope = _factory!.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PokerDbContext>();
        var adjustment = new FinancialEntryEntity
        {
            Id = Guid.NewGuid(),
            GameId = _gameId,
            ParticipantId = _participantId,
            ActorAccountId = _ownerId,
            EntryType = FinancialEntryType.Adjustment,
            PointQuantity = points,
            AdjustmentLinkage = AdjustmentLinkage.Independent,
            IdempotencyKey = "direct-adjustment-entry",
            RecordedAt = DateTimeOffset.UtcNow,
            CorrelationId = "direct-adjustment",
        };
        var unrelated = new FinancialEntryEntity
        {
            Id = Guid.NewGuid(),
            GameId = _gameId,
            ParticipantId = _participantId,
            ActorAccountId = _ownerId,
            EntryType = FinancialEntryType.Adjustment,
            PointQuantity = 5,
            AdjustmentLinkage = AdjustmentLinkage.Independent,
            IdempotencyKey = "direct-unrelated-adjustment-entry",
            RecordedAt = DateTimeOffset.UtcNow,
            CorrelationId = "unrelated-adjustment",
        };
        db.FinancialEntries.AddRange(adjustment, unrelated);
        await db.SaveChangesAsync();

        using var client = BuyInClient();
        using var reversalMessage = new HttpRequestMessage(HttpMethod.Post, ReversalPath)
        {
            Content = JsonContent.Create(new ReversalRequest(
                _participantId, adjustment.Id, 1, "Recount correction")),
        };
        reversalMessage.Headers.Authorization = new AuthenticationHeaderValue("Bearer", CreateToken());
        reversalMessage.Headers.Add("Idempotency-Key", "direct-adjustment-reversal");
        using var response = await client.SendAsync(reversalMessage);
        response.EnsureSuccessStatusCode();

        db.ChangeTracker.Clear();
        var reversal = Assert.Single(await db.FinancialReversals.ToArrayAsync());
        Assert.Equal(adjustment.Id, reversal.OriginalEntryId);
        Assert.True(await db.FinancialEntries.AnyAsync(entry => entry.Id == unrelated.Id));
        Assert.Equal(points, (await db.FinancialEntries.SingleAsync(entry => entry.Id == adjustment.Id)).PointQuantity);
    }

    [Theory]
    [InlineData("12.34", 1, 1234)]
    [InlineData("1.00", 1, 34, 33, 33)] // T11
    [InlineData("60.01", 9, 601, 600, 600, 600, 600, 600, 600, 600, 600, 600)] // G03 I
    public async Task ExpenseReversalRemovesActiveExpenseAndIsReplaySafe(
        string amount, int payerOrder, params int[] expected)
    {
        var participants = new List<Guid> { _participantId };
        for (var order = 2; order <= expected.Length; order++)
            participants.Add(await AddExpenseParticipantAsync(order));
        var payer = participants[payerOrder - 1];
        using var client = BuyInClient();
        using var expenseRequest = ExpenseMessage("expense-reversal-original",
            ExpenseInput(1, participants.Where(id => id != payer).ToArray()) with
            { Amount = amount, PayerParticipantId = payer, Description = "Synthetic expense" });
        using var expenseResponse = await client.SendAsync(expenseRequest);
        expenseResponse.EnsureSuccessStatusCode();
        var expense = await expenseResponse.Content.ReadFromJsonAsync<ExpenseReceipt>();
        var before = await client.GetFromJsonAsync<ExpenseLedger>(ExpensePath);
        var shares = Assert.Single(before!.Expenses).Allocations;
        Assert.Equal(participants, shares.Select(s => s.ParticipantId));
        Assert.Equal(expected.Select(value => (long)value), shares.Select(s => s.MinorUnits));

        using var reversalMessage = new HttpRequestMessage(HttpMethod.Post, ReversalPath)
        {
            Content = JsonContent.Create(new ReversalRequest(
                payer, expense!.EntryId, 2, "Expense removed")),
        };
        reversalMessage.Headers.Authorization = new AuthenticationHeaderValue("Bearer", CreateToken());
        reversalMessage.Headers.Add("Idempotency-Key", "expense-reversal-key");
        using var reversalResponse = await client.SendAsync(reversalMessage);
        reversalResponse.EnsureSuccessStatusCode();

        using var retryMessage = new HttpRequestMessage(HttpMethod.Post, ReversalPath)
        {
            Content = JsonContent.Create(new ReversalRequest(
                payer, expense.EntryId, 2, "Expense removed")),
        };
        retryMessage.Headers.Authorization = new AuthenticationHeaderValue("Bearer", CreateToken());
        retryMessage.Headers.Add("Idempotency-Key", "expense-reversal-key");
        using var retryResponse = await client.SendAsync(retryMessage);
        retryResponse.EnsureSuccessStatusCode();

        var ledger = await client.GetFromJsonAsync<ExpenseLedger>(ExpensePath);
        Assert.Empty(ledger!.Expenses);
        await using var scope = _factory!.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PokerDbContext>();
        var reversal = Assert.Single(await db.FinancialReversals.ToArrayAsync());
        Assert.Equal(FinancialEntryType.Expense, reversal.OriginalEntryType);
    }

    [Fact]
    public async Task T10ReversalReplayRestoresOnlyOneHalfAtCap()
    {
        using var client = BuyInClient();
        (await client.PutAsJsonAsync(BuyInPath + "/settings", new BuyInSettings("10.00", 200, 20, 1)))
            .EnsureSuccessStatusCode();
        using var initial = PurchaseRequest("initial", 19, 2);
        (await client.SendAsync(initial)).EnsureSuccessStatusCode();
        using var over = PurchaseRequest("over", 2, 3);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.SendAsync(over)).StatusCode);
        using var last = PurchaseRequest("last", 1, 3);
        using var response = await client.SendAsync(last);
        var purchase = await response.EnsureSuccessStatusCode().Content.ReadFromJsonAsync<BuyInReceipt>();

        async Task<ReversalReceipt> ReverseAsync()
        {
            using var message = new HttpRequestMessage(HttpMethod.Post, ReversalPath)
            {
                Content = JsonContent.Create(new ReversalRequest(_participantId, purchase!.EntryId, 4, "Half too many")),
            };
            message.Headers.Add("Idempotency-Key", "reverse-half");
            using var result = await client.SendAsync(message);
            return (await result.EnsureSuccessStatusCode().Content.ReadFromJsonAsync<ReversalReceipt>())!;
        }

        var original = await ReverseAsync();
        using var fractional = ReturnMessage("fractional-return",
            new ReturnRequest(_participantId, null, "0.333", 5, "Other"));
        Assert.Equal(HttpStatusCode.BadRequest, (await client.SendAsync(fractional)).StatusCode);
        using var reuse = PurchaseRequest("reuse", 1, 5);
        (await client.SendAsync(reuse)).EnsureSuccessStatusCode();
        var replay = await ReverseAsync();
        Assert.Equal(5, replay.Version);
        Assert.Equal(Assert.Single(original.ReversalEntryIds), Assert.Single(replay.ReversalEntryIds));
        using var extra = PurchaseRequest("extra", 1, 6);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.SendAsync(extra)).StatusCode);
        var ledger = await client.GetFromJsonAsync<BuyInLedger>(BuyInPath);
        Assert.Equal(6, ledger!.Version);
        Assert.Equal(new BuyInTotal(_participantId, 20, 2000, "100.00"), Assert.Single(ledger.Totals));
    }

    [Fact]
    public async Task ReversedPurchaseRestoresT10CapacityAndD100UnlocksSettings()
    {
        using var client = BuyInClient();

        using var configureMessage = new HttpRequestMessage(HttpMethod.Put,
            $"/api/v1/groups/{_groupId}/games/{_gameId}/buy-ins/settings")
        {
            Content = JsonContent.Create(new BuyInSettings("10.00", 200, 2, 1)),
        };
        configureMessage.Headers.Authorization = new AuthenticationHeaderValue("Bearer", CreateToken());
        using var configureResponse = await client.SendAsync(configureMessage);
        configureResponse.EnsureSuccessStatusCode();

        using var firstPurchase = PurchaseRequest("t10-first", 2, 2);
        using var firstResponse = await client.SendAsync(firstPurchase);
        firstResponse.EnsureSuccessStatusCode();
        var purchase = await firstResponse.Content.ReadFromJsonAsync<BuyInReceipt>();

        using var reversalMessage = new HttpRequestMessage(HttpMethod.Post, ReversalPath)
        {
            Content = JsonContent.Create(new ReversalRequest(
                _participantId, purchase!.EntryId, 3, "Restore capacity")),
        };
        reversalMessage.Headers.Authorization = new AuthenticationHeaderValue("Bearer", CreateToken());
        reversalMessage.Headers.Add("Idempotency-Key", "t10-reversal");
        using var reversalResponse = await client.SendAsync(reversalMessage);
        reversalResponse.EnsureSuccessStatusCode();

        using var reuse = PurchaseRequest("t10-reuse", 2, 4);
        using var reuseResponse = await client.SendAsync(reuse);
        reuseResponse.EnsureSuccessStatusCode();
        var reusedPurchase = await reuseResponse.Content.ReadFromJsonAsync<BuyInReceipt>();

        using var reverseReuseMessage = new HttpRequestMessage(HttpMethod.Post, ReversalPath)
        {
            Content = JsonContent.Create(new ReversalRequest(
                _participantId, reusedPurchase!.EntryId, 5, "Complete D100 test")),
        };
        reverseReuseMessage.Headers.Authorization = new AuthenticationHeaderValue("Bearer", CreateToken());
        reverseReuseMessage.Headers.Add("Idempotency-Key", "t10-reverse-reuse");
        using var reverseReuseResponse = await client.SendAsync(reverseReuseMessage);
        reverseReuseResponse.EnsureSuccessStatusCode();

        using var settingsMessage = new HttpRequestMessage(HttpMethod.Put,
            $"/api/v1/groups/{_groupId}/games/{_gameId}/buy-ins/settings")
        {
            Content = JsonContent.Create(new BuyInSettings("12.00", 240, null, 6)),
        };
        settingsMessage.Headers.Authorization = new AuthenticationHeaderValue("Bearer", CreateToken());
        using var settingsResponse = await client.SendAsync(settingsMessage);
        settingsResponse.EnsureSuccessStatusCode();
    }

    [Fact]
    public async Task InvalidOrRepeatedReversalCreatesNoPartialEffect()
    {
        using var client = BuyInClient();
        using var purchase = PurchaseRequest("reverse-invalid-original", 1, 1);
        using var purchaseResponse = await client.SendAsync(purchase);
        purchaseResponse.EnsureSuccessStatusCode();
        var receipt = await purchaseResponse.Content.ReadFromJsonAsync<BuyInReceipt>();

        using var invalidMessage = new HttpRequestMessage(HttpMethod.Post, ReversalPath)
        {
            Content = JsonContent.Create(new ReversalRequest(
                _participantId,
                receipt!.EntryId,
                2,
                " ")),
        };
        invalidMessage.Headers.Authorization = new AuthenticationHeaderValue("Bearer", CreateToken());
        invalidMessage.Headers.Add("Idempotency-Key", "invalid-reversal");
        using var invalidResponse = await client.SendAsync(invalidMessage);
        Assert.Equal(HttpStatusCode.BadRequest, invalidResponse.StatusCode);

        using var missingMessage = new HttpRequestMessage(HttpMethod.Post, ReversalPath)
        {
            Content = JsonContent.Create(new ReversalRequest(
                _participantId,
                Guid.NewGuid(),
                2,
                "Missing entry")),
        };
        missingMessage.Headers.Authorization = new AuthenticationHeaderValue("Bearer", CreateToken());
        missingMessage.Headers.Add("Idempotency-Key", "missing-reversal");
        using var missingResponse = await client.SendAsync(missingMessage);
        Assert.True(missingResponse.StatusCode is HttpStatusCode.Forbidden or HttpStatusCode.NotFound);

        await using var scope = _factory!.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PokerDbContext>();
        Assert.Empty(await db.FinancialReversals.ToArrayAsync());
        Assert.Single(await db.FinancialEntries.ToArrayAsync());
        Assert.Equal(2, await db.Games.Where(game => game.Id == _gameId)
            .Select(game => game.RowVersion).SingleAsync());
    }
}
