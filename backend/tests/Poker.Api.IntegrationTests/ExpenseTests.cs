using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using Poker.Application.Financial;
using Poker.Domain.Authorization;
using Poker.Domain.Financial;
using Poker.Infrastructure.Persistence;
using Poker.Infrastructure.Persistence.Entities;

namespace Poker.Api.IntegrationTests;

public class ExpenseRulesTests
{
    [Fact]
    public void AllocatesMinorUnitRemaindersByOriginalJoinOrderAndIncludesPayerOnce()
    {
        var skipped = Guid.NewGuid();
        var first = Guid.NewGuid();
        var second = Guid.NewGuid();
        var payer = Guid.NewGuid();
        var allocation = ExpenseAllocation.Allocate(
            100,
            payer,
            [payer, first, second],
            [
                new ExpenseParticipantOrder(payer, 4),
                new ExpenseParticipantOrder(second, 3),
                new ExpenseParticipantOrder(skipped, 1),
                new ExpenseParticipantOrder(first, 2),
            ]);

        Assert.Equal(
            new[] { new ExpenseShare(first, 34), new ExpenseShare(second, 33), new ExpenseShare(payer, 33) },
            allocation);
        Assert.Equal(100, allocation.Sum(item => item.MinorUnits));
    }

    [Fact]
    public void SettlementRoundingIncludesExactExpenseAllocationBalances()
    {
        var payer = Guid.NewGuid();
        var second = Guid.NewGuid();
        var third = Guid.NewGuid();
        var shares = ExpenseAllocation.Allocate(
            100,
            payer,
            [second, third],
            [
                new ExpenseParticipantOrder(payer, 1),
                new ExpenseParticipantOrder(second, 2),
                new ExpenseParticipantOrder(third, 3),
            ]);
        var shareByParticipant = shares.ToDictionary(item => item.ParticipantId, item => item.MinorUnits);
        var expenseNet = new Dictionary<Guid, long>
        {
            [payer] = 100 - shareByParticipant[payer],
            [second] = -shareByParticipant[second],
            [third] = -shareByParticipant[third],
        };

        var balances = SettlementMoney.Allocate(
            [
                new SettlementBalanceInput(payer, 1, -13_500, expenseNet[payer]),
                new SettlementBalanceInput(second, 2, 6_700, expenseNet[second]),
                new SettlementBalanceInput(third, 3, 6_800, expenseNet[third]),
            ],
            0.01m,
            2,
            200);

        Assert.Equal(new long[] { -1, 0, 1 }, balances.Select(item => item.MinorUnits));
        Assert.Equal(0, balances.Sum(item => item.MinorUnits));
    }

    [Fact]
    public void ExpenseAllocationReconcilesAcrossMinorUnitAndContributorBoundaries()
    {
        for (var contributorCount = 1; contributorCount <= 8; contributorCount++)
        {
            var participants = Enumerable.Range(1, contributorCount)
                .Select(index => new ExpenseParticipantOrder(Guid.NewGuid(), index))
                .ToArray();
            for (long amount = 1; amount <= 257; amount++)
            {
                var allocation = ExpenseAllocation.Allocate(
                    amount,
                    participants[^1].ParticipantId,
                    participants.Select(item => item.ParticipantId).ToArray(),
                    participants);

                Assert.Equal(amount, allocation.Sum(item => item.MinorUnits));
                Assert.Equal(contributorCount, allocation.Count);
                Assert.All(allocation, item => Assert.True(item.MinorUnits >= 0));
                Assert.True(allocation.Max(item => item.MinorUnits) - allocation.Min(item => item.MinorUnits) <= 1);
                var remainder = amount % contributorCount;
                for (var index = 0; index < contributorCount; index++)
                    Assert.Equal(index < remainder, allocation[index].MinorUnits > amount / contributorCount);
            }
        }
    }

    [Fact]
    public void RejectsUnknownParticipantsAndInvalidAmounts()
    {
        var payer = Guid.NewGuid();
        var other = Guid.NewGuid();
        var order = new[] { new ExpenseParticipantOrder(payer, 1) };

        Assert.Throws<ExpenseValidationException>(() =>
            ExpenseAllocation.Allocate(0, payer, [], order));
        Assert.Throws<ExpenseValidationException>(() =>
            ExpenseAllocation.Allocate(10, payer, [other], order));
    }

    [Theory]
    [InlineData("USD")]
    [InlineData("INR")]
    public void UsesExactGameCurrencyAndIncludesPayerOnce(string currency)
    {
        var payer = Guid.NewGuid();
        var other = Guid.NewGuid();
        var included = ExpenseRules.Validate("1000000.00", currency, " Snacks ", " Food ", " Synthetic ", payer, [payer, other]);
        var omitted = ExpenseRules.Validate("0.01", currency, "Snacks", null, null, payer, [other]);

        Assert.Equal(100_000_000, included.MinorUnits);
        Assert.Equal("1000000.00", included.Amount);
        Assert.Equal(currency, included.CurrencyCode);
        Assert.Equal("Snacks", included.Description);
        Assert.Equal("Food", included.Category);
        Assert.Equal("Synthetic", included.Note);
        Assert.Equal(new[] { payer, other }, included.ContributorParticipantIds);
        Assert.Equal(1, omitted.MinorUnits);
        Assert.Equal(new[] { other, payer }, omitted.ContributorParticipantIds);
        Assert.Equal(new[] { payer }, ExpenseRules.NormalizeContributorIds(payer, []));
    }

    [Theory]
    [InlineData("0")]
    [InlineData("-1")]
    [InlineData("1.001")]
    [InlineData("1000000.01")]
    [InlineData("1e2")]
    [InlineData("1,000")]
    [InlineData("1.")]
    public void RejectsUnsupportedAmounts(string amount)
    {
        var payer = Guid.NewGuid();
        Assert.Throws<ExpenseValidationException>(() =>
            ExpenseRules.Validate(amount, "USD", "Snacks", null, null, payer, []));
    }

    [Fact]
    public void RejectsInvalidCurrencyTextAndContributors()
    {
        var payer = Guid.NewGuid();
        Assert.Throws<ExpenseValidationException>(() =>
            ExpenseRules.Validate("1", "EUR", "Snacks", null, null, payer, []));
        Assert.Throws<ExpenseValidationException>(() =>
            ExpenseRules.Validate("1", "USD", " ", null, null, payer, []));
        Assert.Throws<ExpenseValidationException>(() =>
            ExpenseRules.Validate("1", "USD", new string('x', 201), null, null, payer, []));
        Assert.Throws<ExpenseValidationException>(() =>
            ExpenseRules.Validate("1", "USD", "Snacks", new string('x', 65), null, payer, []));
        Assert.Throws<ExpenseValidationException>(() =>
            ExpenseRules.Validate("1", "USD", "Snacks", null, new string('x', 501), payer, []));
        Assert.Throws<ExpenseValidationException>(() =>
            ExpenseRules.Validate("1", "USD", "Synthetic\0description", null, null, payer, []));
        Assert.Throws<ExpenseValidationException>(() =>
            ExpenseRules.Validate("1", "USD", "Snacks", "Synthetic\0category", null, payer, []));
        Assert.Throws<ExpenseValidationException>(() =>
            ExpenseRules.Validate("1", "USD", "Snacks", null, "Synthetic\0note", payer, []));
        Assert.Throws<ExpenseValidationException>(() =>
            ExpenseRules.NormalizeContributorIds(payer, [payer, payer]));
        Assert.Throws<ExpenseValidationException>(() =>
            ExpenseRules.NormalizeContributorIds(payer, [Guid.Empty]));
        Assert.Throws<ExpenseValidationException>(() =>
            ExpenseRules.NormalizeContributorIds(payer, null));
    }
}

public sealed partial class FinancialCommandEndToEndTests
{
    private string ExpensePath => $"/api/v1/groups/{_groupId}/games/{_gameId}/expenses";
    private string ExpenseDefaultsPath => ExpensePath + "/defaults";

    private HttpRequestMessage ExpenseMessage(string key, ExpenseRequest request)
    {
        var message = new HttpRequestMessage(HttpMethod.Post, ExpensePath)
        {
            Content = JsonContent.Create(request),
        };
        message.Headers.Add("Idempotency-Key", key);
        return message;
    }

    private HttpRequestMessage ExpenseDefaultsMessage(string key, ExpenseDefaultsRequest request)
    {
        var message = new HttpRequestMessage(HttpMethod.Put, ExpenseDefaultsPath)
        {
            Content = JsonContent.Create(request),
        };
        message.Headers.Add("Idempotency-Key", key);
        return message;
    }

    private ExpenseRequest ExpenseInput(long version, params Guid[] contributors) =>
        new("60.00", "Synthetic snacks", "Food", "Synthetic note", _participantId, contributors, version);

    private async Task<Guid> AddExpenseParticipantAsync(int joinOrder = 2)
    {
        await using var scope = _factory!.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PokerDbContext>();
        var profile = new ProfileEntity
        {
            Id = Guid.NewGuid(),
            GroupId = _groupId,
            DisplayName = "Synthetic expense participant",
            Version = 1,
        };
        var participant = new GameParticipantEntity
        {
            Id = Guid.NewGuid(),
            GroupId = _groupId,
            GameId = _gameId,
            ProfileId = profile.Id,
            JoinOrder = joinOrder,
        };
        db.AddRange(profile, participant);
        await db.SaveChangesAsync();
        return participant.Id;
    }

    [Fact]
    public async Task RecordsPayerExactlyOnceAndRetriesWithoutDuplicateEffects()
    {
        var other = await AddExpenseParticipantAsync();
        using var client = BuyInClient();
        var request = ExpenseInput(1, other);

        using var first = ExpenseMessage("expense-once", request);
        using var firstResponse = await client.SendAsync(first);
        firstResponse.EnsureSuccessStatusCode();
        var original = await firstResponse.Content.ReadFromJsonAsync<ExpenseReceipt>();
        Assert.NotNull(original);
        Assert.Equal("60.00", original.Amount);
        Assert.Equal("USD", original.CurrencyCode);
        Assert.Equal(2, original.Version);

        using var retry = ExpenseMessage("expense-once", request);
        using var retryResponse = await client.SendAsync(retry);
        retryResponse.EnsureSuccessStatusCode();
        Assert.Equal(original, await retryResponse.Content.ReadFromJsonAsync<ExpenseReceipt>());

        using var changed = ExpenseMessage("expense-once", request with { Amount = "61.00" });
        Assert.Equal(HttpStatusCode.Conflict, (await client.SendAsync(changed)).StatusCode);
        using var stale = ExpenseMessage("expense-stale", ExpenseInput(1, other));
        Assert.Equal(HttpStatusCode.Conflict, (await client.SendAsync(stale)).StatusCode);

        var ledger = await client.GetFromJsonAsync<ExpenseLedger>(ExpensePath);
        Assert.NotNull(ledger);
        Assert.True(ledger.CanManage);
        var item = Assert.Single(ledger.Expenses);
        Assert.Equal(original.EntryId, item.EntryId);
        Assert.Equal("Synthetic snacks", item.Description);
        Assert.Equal("Food", item.Category);
        Assert.Equal("Synthetic note", item.Note);
        Assert.Equal(new[] { _participantId, other }, item.ContributorParticipantIds);

        await using var scope = _factory!.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PokerDbContext>();
        var entry = await db.FinancialEntries.AsNoTracking().SingleAsync();
        Assert.Equal(FinancialEntryType.Expense, entry.EntryType);
        Assert.Equal(6000m, entry.MinorUnitAmount);
        Assert.Equal(_participantId, entry.ParticipantId);
        Assert.Equal(2, await db.ExpenseContributors.CountAsync());
        Assert.Equal(1, await db.FinancialCommands.CountAsync());
        Assert.Equal(1, await db.AuditEvents.CountAsync());
        Assert.Equal(1, await db.RealtimeOutbox.CountAsync());
        Assert.Equal(2, await db.Games.Where(game => game.Id == _gameId)
            .Select(game => game.RowVersion).SingleAsync());

        var remove = $"/api/v1/groups/{_groupId}/games/{_gameId}/participants/{other}?expectedVersion=2";
        Assert.Equal(HttpStatusCode.Conflict, (await client.DeleteAsync(remove)).StatusCode);
    }

    [Fact]
    public async Task CannotRemoveParticipantUsedOnlyByExpenseDefaults()
    {
        var other = await AddExpenseParticipantAsync();
        using var client = BuyInClient();
        using var defaults = ExpenseDefaultsMessage(
            "defaults-block-removal",
            new ExpenseDefaultsRequest([other], 1));
        using var defaultsResponse = await client.SendAsync(defaults);
        defaultsResponse.EnsureSuccessStatusCode();
        var receipt = await defaultsResponse.Content.ReadFromJsonAsync<ExpenseDefaultsReceipt>();
        Assert.NotNull(receipt);
        Assert.Equal(2, receipt.Version);

        var removePath = $"/api/v1/groups/{_groupId}/games/{_gameId}/participants/{other}?expectedVersion={receipt.Version}";
        using var remove = await client.DeleteAsync(removePath);
        Assert.Equal(HttpStatusCode.Conflict, remove.StatusCode);

        await using var scope = _factory!.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PokerDbContext>();
        Assert.True(await db.GameParticipants.AnyAsync(item => item.Id == other && item.GameId == _gameId));
        Assert.True(await db.GameExpenseDefaultContributors.AnyAsync(
            item => item.ParticipantId == other && item.GameId == _gameId));
        Assert.Equal(receipt.Version, await db.Games.Where(item => item.Id == _gameId)
            .Select(item => item.RowVersion).SingleAsync());
    }

    [Fact]
    public async Task ReplaysExistingCustomExpenseIdempotencyFingerprint()
    {
        const string key = "legacy-expense-command";
        var request = ExpenseInput(1);
        var fingerprintBytes = JsonSerializer.SerializeToUtf8Bytes(new
        {
            CommandType = "game.expense.v1",
            Operation = Poker.Domain.Authorization.GroupOperation.ManageExpenses,
            ExpectedVersion = 1L,
            Request = new
            {
                request.Amount,
                request.Description,
                request.Category,
                request.Note,
                request.PayerParticipantId,
                request.ContributorParticipantIds,
                request.ExpectedVersion,
            },
        });
        var receipt = new ExpenseReceipt(Guid.NewGuid(), "60.00", "USD", 2);
        await using (var seedScope = _factory!.Services.CreateAsyncScope())
        {
            var seedDb = seedScope.ServiceProvider.GetRequiredService<PokerDbContext>();
            seedDb.FinancialCommands.Add(new FinancialCommandEntity
            {
                Id = Guid.NewGuid(),
                GroupId = _groupId,
                GameId = _gameId,
                ActorAccountId = _ownerId,
                IdempotencyKey = key,
                Fingerprint = Convert.ToHexString(SHA256.HashData(fingerprintBytes)),
                ResultJson = JsonSerializer.Serialize(receipt),
                ResultVersion = receipt.Version,
                CreatedAt = DateTimeOffset.UtcNow,
            });
            await seedDb.SaveChangesAsync();
        }

        using var client = BuyInClient();
        using var response = await client.SendAsync(ExpenseMessage(key, request));
        response.EnsureSuccessStatusCode();
        Assert.Equal(receipt, await response.Content.ReadFromJsonAsync<ExpenseReceipt>());

        await using var verifyScope = _factory!.Services.CreateAsyncScope();
        var verifyDb = verifyScope.ServiceProvider.GetRequiredService<PokerDbContext>();
        Assert.Empty(await verifyDb.FinancialEntries.ToArrayAsync());
        Assert.Equal(1, await verifyDb.FinancialCommands.CountAsync());
        Assert.Empty(await verifyDb.AuditEvents.ToArrayAsync());
        Assert.Equal(1, await verifyDb.Games.Where(game => game.Id == _gameId)
            .Select(game => game.RowVersion).SingleAsync());
    }

    [Fact]
    public async Task T11InputPersistsOneHundredCentsAndThreeUniqueContributors()
    {
        var second = await AddExpenseParticipantAsync();
        var third = await AddExpenseParticipantAsync(3);
        using var client = BuyInClient();
        using var request = ExpenseMessage("t11-expense",
            ExpenseInput(1, second, third) with { Amount = "1.00" });
        using var response = await client.SendAsync(request);
        response.EnsureSuccessStatusCode();

        var ledger = await client.GetFromJsonAsync<ExpenseLedger>(ExpensePath);
        var item = Assert.Single(ledger!.Expenses);
        Assert.Equal("1.00", item.Amount);
        Assert.Equal(new[] { _participantId, second, third }, item.ContributorParticipantIds);
        await using var scope = _factory!.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PokerDbContext>();
        Assert.Equal(100m, (await db.FinancialEntries.AsNoTracking().SingleAsync()).MinorUnitAmount);
    }

    [Fact]
    public async Task DefaultsRecalculateDefaultSharesAndPreserveCustomSnapshots()
    {
        var second = await AddExpenseParticipantAsync();
        var third = await AddExpenseParticipantAsync(3);
        using var client = BuyInClient();
        var proposalId = Guid.NewGuid();
        await using (var seedScope = _factory!.Services.CreateAsyncScope())
        {
            var seedDb = seedScope.ServiceProvider.GetRequiredService<PokerDbContext>();
            seedDb.SettlementProposals.Add(new SettlementProposalEntity
            {
                Id = proposalId,
                GameId = _gameId,
                SourceGameVersion = 1,
                Status = SettlementProposalStatus.Draft,
            });
            var instructionId = Guid.NewGuid();
            seedDb.SettlementInstructions.Add(new SettlementInstructionEntity
            {
                Id = instructionId,
                ProposalId = proposalId,
                GameId = _gameId,
                PayerParticipantId = _participantId,
                RecipientParticipantId = second,
            });
            seedDb.SettlementAllocations.Add(new SettlementAllocationEntity
            {
                Id = Guid.NewGuid(),
                InstructionId = instructionId,
                GameId = _gameId,
                MinorUnitAmount = 5,
                Origin = SettlementAllocationOrigin.Custom,
            });
            await seedDb.SaveChangesAsync();
        }

        using var initialDefaults = ExpenseDefaultsMessage(
            "expense-defaults-initial",
            new ExpenseDefaultsRequest([second], 1));
        using var initialDefaultsResponse = await client.SendAsync(initialDefaults);
        initialDefaultsResponse.EnsureSuccessStatusCode();

        using var staleDefaults = ExpenseDefaultsMessage(
            "expense-defaults-stale",
            new ExpenseDefaultsRequest([third], 1));
        using var staleDefaultsResponse = await client.SendAsync(staleDefaults);
        Assert.Equal(HttpStatusCode.Conflict, staleDefaultsResponse.StatusCode);

        using var defaultExpense = ExpenseMessage(
            "expense-uses-defaults",
            ExpenseInput(2) with { ContributorParticipantIds = [], UseGameDefaults = true, Amount = "1.00" });
        using var defaultExpenseResponse = await client.SendAsync(defaultExpense);
        defaultExpenseResponse.EnsureSuccessStatusCode();

        using var customExpense = ExpenseMessage(
            "expense-custom-override",
            ExpenseInput(3, second) with { Amount = "1.00" });
        using var customExpenseResponse = await client.SendAsync(customExpense);
        customExpenseResponse.EnsureSuccessStatusCode();

        var updatedDefaultRequest = new ExpenseDefaultsRequest([third, second], 4);
        using var updatedDefaults = ExpenseDefaultsMessage("expense-defaults-update", updatedDefaultRequest);
        using var updatedDefaultsResponse = await client.SendAsync(updatedDefaults);
        updatedDefaultsResponse.EnsureSuccessStatusCode();
        var updatedDefaultsReceipt =
            await updatedDefaultsResponse.Content.ReadFromJsonAsync<ExpenseDefaultsReceipt>();
        Assert.NotNull(updatedDefaultsReceipt);
        Assert.Equal(5, updatedDefaultsReceipt.Version);
        Assert.Equal(1, updatedDefaultsReceipt.RecalculatedExpenseCount);
        Assert.Equal(new[] { second, third }, updatedDefaultsReceipt.ContributorParticipantIds);

        using var retry = ExpenseDefaultsMessage("expense-defaults-update", updatedDefaultRequest);
        using var retryResponse = await client.SendAsync(retry);
        retryResponse.EnsureSuccessStatusCode();
        var retryReceipt = await retryResponse.Content.ReadFromJsonAsync<ExpenseDefaultsReceipt>();
        Assert.NotNull(retryReceipt);
        Assert.Equal(updatedDefaultsReceipt.Version, retryReceipt.Version);
        Assert.Equal(
            updatedDefaultsReceipt.ContributorParticipantIds,
            retryReceipt.ContributorParticipantIds);
        Assert.Equal(updatedDefaultsReceipt.RecalculatedExpenseCount, retryReceipt.RecalculatedExpenseCount);

        var ledger = await client.GetFromJsonAsync<ExpenseLedger>(ExpensePath);
        Assert.NotNull(ledger);
        Assert.Equal(5, ledger.Version);
        Assert.Equal(new[] { second, third }, ledger.DefaultContributorParticipantIds);
        var defaultItem = Assert.Single(ledger.Expenses, item => item.UsesGameDefaults);
        Assert.Equal(
            new[]
            {
                new ExpenseAllocationView(_participantId, 34, "0.34"),
                new ExpenseAllocationView(second, 33, "0.33"),
                new ExpenseAllocationView(third, 33, "0.33"),
            },
            defaultItem.Allocations);
        var customItem = Assert.Single(ledger.Expenses, item => !item.UsesGameDefaults);
        Assert.Equal(
            new[]
            {
                new ExpenseAllocationView(_participantId, 50, "0.50"),
                new ExpenseAllocationView(second, 50, "0.50"),
            },
            customItem.Allocations);

        using var clearDefaults = ExpenseDefaultsMessage(
            "expense-defaults-clear-blocked",
            new ExpenseDefaultsRequest([], 5));
        using var clearDefaultsResponse = await client.SendAsync(clearDefaults);
        Assert.Equal(HttpStatusCode.BadRequest, clearDefaultsResponse.StatusCode);

        await using var scope = _factory!.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PokerDbContext>();
        Assert.Equal(5, await db.Games.Where(game => game.Id == _gameId)
            .Select(game => game.RowVersion).SingleAsync());
        Assert.Equal(4, await db.FinancialCommands.CountAsync());
        Assert.Equal(4, await db.AuditEvents.CountAsync());
        Assert.Equal(4, await db.RealtimeOutbox.CountAsync());
        Assert.Equal(200, await db.ExpenseContributors.SumAsync(item => item.ShareMinorUnits));
        var staleDraft = await db.SettlementProposals.SingleAsync(item => item.Id == proposalId);
        Assert.Equal(SettlementProposalStatus.Draft, staleDraft.Status);
        Assert.Equal(1, staleDraft.SourceGameVersion);
        Assert.Equal(5m, await db.SettlementAllocations
            .Where(item => item.GameId == _gameId)
            .SumAsync(item => item.MinorUnitAmount));
    }

    [Fact]
    public async Task CannotRecordWithEmptyGameDefaults()
    {
        using var client = BuyInClient();
        using var request = ExpenseMessage(
            "expense-empty-defaults",
            ExpenseInput(1) with { ContributorParticipantIds = [], UseGameDefaults = true });
        using var response = await client.SendAsync(request);
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);

        await using var scope = _factory!.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PokerDbContext>();
        Assert.Empty(await db.FinancialEntries.ToArrayAsync());
        Assert.Empty(await db.FinancialCommands.ToArrayAsync());
        Assert.Empty(await db.AuditEvents.ToArrayAsync());
        Assert.Equal(1, await db.Games.Where(game => game.Id == _gameId)
            .Select(game => game.RowVersion).SingleAsync());
    }

    [Fact]
    public async Task RejectsInvalidInputsAndOutOfGameContributorsAtomically()
    {
        using var client = BuyInClient();
        var invalid = new[]
        {
            ExpenseInput(1) with { Amount = "1.001" },
            ExpenseInput(1) with { Amount = "1000000.01" },
            ExpenseInput(1) with { Description = "" },
            ExpenseInput(1) with { ContributorParticipantIds = [_participantId, _participantId] },
            ExpenseInput(1) with { ContributorParticipantIds = null },
        };
        for (var index = 0; index < invalid.Length; index++)
        {
            using var request = ExpenseMessage($"invalid-expense-{index}", invalid[index]);
            Assert.Equal(HttpStatusCode.BadRequest, (await client.SendAsync(request)).StatusCode);
        }

        using var outsider = ExpenseMessage("outside-game", ExpenseInput(1, Guid.NewGuid()));
        Assert.Equal(HttpStatusCode.Forbidden, (await client.SendAsync(outsider)).StatusCode);

        await using var scope = _factory!.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PokerDbContext>();
        Assert.Empty(await db.FinancialEntries.ToArrayAsync());
        Assert.Empty(await db.ExpenseContributors.ToArrayAsync());
        Assert.Empty(await db.FinancialCommands.ToArrayAsync());
        Assert.Empty(await db.AuditEvents.ToArrayAsync());
        Assert.Empty(await db.RealtimeOutbox.ToArrayAsync());
        Assert.Equal(1, await db.Games.Where(game => game.Id == _gameId)
            .Select(game => game.RowVersion).SingleAsync());
    }

    [Theory]
    [InlineData("description")]
    [InlineData("category")]
    [InlineData("note")]
    public async Task RejectsNulTextWithoutFinancialEffects(string field)
    {
        var input = ExpenseInput(1);
        input = field switch
        {
            "description" => input with { Description = "Synthetic\0description" },
            "category" => input with { Category = "Synthetic\0category" },
            "note" => input with { Note = "Synthetic\0note" },
            _ => throw new ArgumentOutOfRangeException(nameof(field)),
        };
        using var client = BuyInClient();
        using var request = ExpenseMessage($"nul-{field}", input);
        using var response = await client.SendAsync(request);
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);

        await using var scope = _factory!.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PokerDbContext>();
        Assert.Empty(await db.FinancialEntries.ToArrayAsync());
        Assert.Empty(await db.ExpenseContributors.ToArrayAsync());
        Assert.Empty(await db.FinancialCommands.ToArrayAsync());
        Assert.Empty(await db.AuditEvents.ToArrayAsync());
        Assert.Empty(await db.RealtimeOutbox.ToArrayAsync());
        Assert.Equal(1, await db.Games.Where(game => game.Id == _gameId)
            .Select(game => game.RowVersion).SingleAsync());
    }

    [Fact]
    public async Task PlayerCannotReadOrRecordExpensesEvenWhenParticipating()
    {
        using (var owner = BuyInClient())
        using (var recorded = ExpenseMessage("private-expense", ExpenseInput(1)))
        using (var response = await owner.SendAsync(recorded))
        {
            response.EnsureSuccessStatusCode();
        }

        await using (var scope = _factory!.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<PokerDbContext>();
            var account = new UserAccountEntity { Id = Guid.NewGuid(), Issuer = Issuer, Subject = "exp01-player" };
            db.UserAccounts.Add(account);
            db.Memberships.Add(new MembershipEntity
            {
                Id = Guid.NewGuid(),
                GroupId = _groupId,
                AccountId = account.Id,
                Role = GroupRole.Player,
            });
            var participant = await db.GameParticipants.Include(item => item.Profile)
                .SingleAsync(item => item.Id == _participantId);
            participant.Profile.AccountId = account.Id;
            await db.SaveChangesAsync();
        }

        using var client = BuyInClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", CreateToken("exp01-player"));
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync(ExpensePath)).StatusCode);
        using var request = ExpenseMessage("player-expense", ExpenseInput(2, _participantId));
        Assert.Equal(HttpStatusCode.Forbidden, (await client.SendAsync(request)).StatusCode);
    }

    [Fact]
    public async Task OrganizerWithoutExpensePermissionCanReadButCannotWrite()
    {
        await using (var scope = _factory!.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<PokerDbContext>();
            var account = new UserAccountEntity { Id = Guid.NewGuid(), Issuer = Issuer, Subject = "exp01-organizer" };
            db.UserAccounts.Add(account);
            db.Memberships.Add(new MembershipEntity
            {
                Id = Guid.NewGuid(),
                GroupId = _groupId,
                AccountId = account.Id,
                Role = GroupRole.Organizer,
                OrganizerPermissions = (long)OrganizerPermission.CreateGames,
            });
            await db.SaveChangesAsync();
        }

        using var client = BuyInClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", CreateToken("exp01-organizer"));
        var ledger = await client.GetFromJsonAsync<ExpenseLedger>(ExpensePath);
        Assert.False(ledger!.CanManage);
        using var request = ExpenseMessage("organizer-expense", ExpenseInput(1));
        Assert.Equal(HttpStatusCode.Forbidden, (await client.SendAsync(request)).StatusCode);
        using var defaultsRequest = ExpenseDefaultsMessage(
            "organizer-expense-defaults",
            new ExpenseDefaultsRequest([], 1));
        Assert.Equal(HttpStatusCode.Forbidden, (await client.SendAsync(defaultsRequest)).StatusCode);
    }

    [Fact]
    public async Task ConcurrentCommandsOnOneVersionCommitOnlyOneExpense()
    {
        using var client = BuyInClient();
        using var first = ExpenseMessage("race-expense-1", ExpenseInput(1));
        using var second = ExpenseMessage("race-expense-2", ExpenseInput(1));
        var responses = await Task.WhenAll(client.SendAsync(first), client.SendAsync(second));
        try
        {
            Assert.Single(responses, response => response.StatusCode == HttpStatusCode.OK);
            Assert.Single(responses, response => response.StatusCode == HttpStatusCode.Conflict);
        }
        finally
        {
            foreach (var response in responses)
                response.Dispose();
        }

        await using var scope = _factory!.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PokerDbContext>();
        Assert.Equal(1, await db.FinancialEntries.CountAsync());
        Assert.Equal(1, await db.ExpenseContributors.CountAsync());
        Assert.Equal(1, await db.FinancialCommands.CountAsync());
        Assert.Equal(1, await db.AuditEvents.CountAsync());
        Assert.Equal(1, await db.RealtimeOutbox.CountAsync());
    }

    [Fact]
    public async Task RecordsInrUsingGameCurrencyAndPreservesExactAmount()
    {
        await using (var scope = _factory!.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<PokerDbContext>();
            await db.Games.Where(game => game.Id == _gameId)
                .ExecuteUpdateAsync(setters => setters.SetProperty(game => game.CurrencyCode, "INR"));
        }

        using var client = BuyInClient();
        using var request = ExpenseMessage("inr-expense", ExpenseInput(1) with { Amount = "1000000.00" });
        using var response = await client.SendAsync(request);
        response.EnsureSuccessStatusCode();
        var receipt = await response.Content.ReadFromJsonAsync<ExpenseReceipt>();
        Assert.Equal("INR", receipt!.CurrencyCode);
        Assert.Equal("1000000.00", receipt.Amount);
        var ledger = await client.GetFromJsonAsync<ExpenseLedger>(ExpensePath);
        Assert.Equal("1000000.00", Assert.Single(ledger!.Expenses).Amount);
        Assert.Equal("INR", ledger.Expenses[0].CurrencyCode);
    }

    [Fact]
    public async Task DatabaseRejectsCrossGameContributorsAndUnsafeDowngrade()
    {
        using var client = BuyInClient();
        using var request = ExpenseMessage("database-expense", ExpenseInput(1));
        using var response = await client.SendAsync(request);
        response.EnsureSuccessStatusCode();
        var receipt = await response.Content.ReadFromJsonAsync<ExpenseReceipt>();

        await using var scope = _factory!.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PokerDbContext>();
        db.ExpenseContributors.Add(new ExpenseContributorEntity
        {
            FinancialEntryId = receipt!.EntryId,
            GameId = Guid.NewGuid(),
            ParticipantId = _participantId,
        });
        var error = await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
        Assert.IsType<PostgresException>(error.InnerException);
        db.ChangeTracker.Clear();
        var downgrade = await Assert.ThrowsAnyAsync<Exception>(
            () => db.Database.MigrateAsync("20261224132148_Led01BuyIns"));
        Assert.True(downgrade is PostgresException || downgrade.InnerException is PostgresException);
        Assert.Single(await db.FinancialEntries.AsNoTracking().Select(entry => entry.Id).ToArrayAsync());
        Assert.Single(await db.ExpenseContributors.AsNoTracking().ToArrayAsync());
    }

    [Fact]
    public async Task Exp02MigrationBackfillsExistingSplitsAsCustomMinorUnitSnapshots()
    {
        var second = await AddExpenseParticipantAsync();
        var third = await AddExpenseParticipantAsync(3);
        var entryId = Guid.NewGuid();

        await using var scope = _factory!.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PokerDbContext>();
        await db.Database.MigrateAsync("20261225142046_Exp01ExpenseRecording");
        await db.Database.ExecuteSqlInterpolatedAsync($"""
            INSERT INTO financial_entries
                ("Id", "GameId", "ParticipantId", "EntryType", "MinorUnitAmount",
                 "HasHalfMinorUnit", "PointQuantity", "ExpenseDescription",
                 "IdempotencyKey", "CorrelationId", "ActorAccountId", "RecordedAt")
            VALUES
                ({entryId}, {_gameId}, {_participantId}, 2, 100,
                 FALSE, 0, 'Synthetic migration expense',
                 'exp02-migration-backfill', 'exp02-migration-backfill', {_ownerId}, {DateTimeOffset.UtcNow})
            """);
        foreach (var participantId in new[] { _participantId, second, third })
        {
            await db.Database.ExecuteSqlInterpolatedAsync($"""
                INSERT INTO expense_contributors ("FinancialEntryId", "ParticipantId", "GameId")
                VALUES ({entryId}, {participantId}, {_gameId})
                """);
        }

        await db.Database.MigrateAsync();

        var entry = await db.FinancialEntries.AsNoTracking().SingleAsync(item => item.Id == entryId);
        Assert.False(entry.UsesGameDefaultContributors);
        var shares = await db.ExpenseContributors.AsNoTracking()
            .Where(item => item.FinancialEntryId == entryId)
            .OrderBy(item => item.Participant.JoinOrder)
            .Select(item => new ExpenseShare(item.ParticipantId, item.ShareMinorUnits))
            .ToArrayAsync();
        Assert.Equal(
            new[]
            {
                new ExpenseShare(_participantId, 34),
                new ExpenseShare(second, 33),
                new ExpenseShare(third, 33),
            },
            shares);
    }
}
