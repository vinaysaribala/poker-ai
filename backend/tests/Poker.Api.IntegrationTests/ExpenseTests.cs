using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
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

    private HttpRequestMessage ExpenseMessage(string key, ExpenseRequest request)
    {
        var message = new HttpRequestMessage(HttpMethod.Post, ExpensePath)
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
}
