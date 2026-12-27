using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Poker.Application.Financial;
using Poker.Domain.Authorization;
using Poker.Infrastructure.Persistence;
using Poker.Infrastructure.Persistence.Entities;

namespace Poker.Api.IntegrationTests;

public sealed partial class FinancialCommandEndToEndTests
{
    [Fact]
    public async Task NewlyAddedParticipantsHaveExplicitActiveProvenance()
    {
        await using var scope = _factory!.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PokerDbContext>();
        var profile = new ProfileEntity
        {
            Id = Guid.NewGuid(),
            GroupId = _groupId,
            DisplayName = "Synthetic participant",
            Version = 1,
        };
        db.Profiles.Add(profile);
        await db.SaveChangesAsync();
        using var client = BuyInClient();
        using var response = await client.PostAsJsonAsync(
            $"/api/v1/groups/{_groupId}/games/{_gameId}/participants",
            new { profileId = profile.Id, isHost = false, expectedVersion = 1 });
        response.EnsureSuccessStatusCode();
        Assert.Equal(ParticipantLifecycleState.Active,
            await db.GameParticipants.AsNoTracking().Where(item => item.ProfileId == profile.Id)
                .Select(item => item.LifecycleState).SingleAsync());
    }

    [Fact]
    public async Task LegacyReturnReceiptRetriesWithoutInferringPurpose()
    {
        await using var scope = _factory!.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PokerDbContext>();
        var legacyRequest = new
        {
            ParticipantId = _participantId,
            Points = (long?)20,
            BuyInUnits = (string?)null,
            ExpectedVersion = 1L,
        };
        var bytes = JsonSerializer.SerializeToUtf8Bytes(new
        {
            CommandType = "game.return.v1",
            Operation = GroupOperation.RecordBuyInsAndReturns,
            ExpectedVersion = 1L,
            Request = legacyRequest,
        });
        var entry = FoundationEntry(FinancialEntryType.Return, "legacy-return");
        entry.PointQuantity = 20;
        var receipt = new ReturnReceipt(entry.Id, _participantId, 20, "0.1", false, entry.RecordedAt, 2);
        var command = new FinancialCommandEntity
        {
            Id = Guid.NewGuid(),
            GroupId = _groupId,
            GameId = _gameId,
            ActorAccountId = _ownerId,
            IdempotencyKey = "legacy-return",
            Fingerprint = Convert.ToHexString(SHA256.HashData(bytes)),
            ResultJson = JsonSerializer.Serialize(receipt),
            ResultVersion = 2,
            CreatedAt = entry.RecordedAt,
        };
        entry.FinancialCommandId = command.Id;
        await db.Games.Where(item => item.Id == _gameId)
            .ExecuteUpdateAsync(setters => setters.SetProperty(item => item.RowVersion, 2));
        db.AddRange(command, entry);
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();

        using var client = BuyInClient();
        using var retry = ReturnMessage("legacy-return", new ReturnRequest(_participantId, 20, null, 1));
        using var retryResponse = await client.SendAsync(retry);
        retryResponse.EnsureSuccessStatusCode();
        Assert.Equal(receipt, await retryResponse.Content.ReadFromJsonAsync<ReturnReceipt>());
        using var changed = ReturnMessage("legacy-return", new ReturnRequest(_participantId, 20, null, 1, "EarlyDeparture"));
        Assert.Equal(HttpStatusCode.Conflict, (await client.SendAsync(changed)).StatusCode);

        using var classified = ReturnMessage("classified-return", new ReturnRequest(_participantId, 350, null, 2, "EarlyDeparture"));
        (await client.SendAsync(classified)).EnsureSuccessStatusCode();
        var entries = await db.FinancialEntries.AsNoTracking().OrderBy(item => item.PointQuantity).ToArrayAsync();
        Assert.Null(entries[0].ReturnPurpose);
        Assert.Equal(ReturnPurpose.EarlyDeparture, entries[1].ReturnPurpose);
        Assert.Equal(ParticipantLifecycleState.Unknown,
            await db.GameParticipants.AsNoTracking().Select(item => item.LifecycleState).SingleAsync());
        Assert.Equal(1, await db.AuditEvents.CountAsync());
    }

    [Fact]
    public async Task NewReturnWithoutPurposeHasNoFinancialEffects()
    {
        using var client = BuyInClient();
        using var request = ReturnMessage("new-unclassified", new ReturnRequest(_participantId, 20, null, 1));
        using var response = await client.SendAsync(request);
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);

        await using var scope = _factory!.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PokerDbContext>();
        Assert.Empty(await db.FinancialEntries.ToArrayAsync());
        Assert.Empty(await db.FinancialCommands.ToArrayAsync());
        Assert.Empty(await db.AuditEvents.ToArrayAsync());
        Assert.Empty(await db.RealtimeOutbox.ToArrayAsync());
        Assert.Equal(1, await db.Games.Select(item => item.RowVersion).SingleAsync());
    }

    [Fact]
    public async Task RejoinPlanIsAuthorizedVersionBoundAndReadOnly()
    {
        var other = await AddExpenseParticipantAsync();
        await using var scope = _factory!.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PokerDbContext>();
        var participant = await db.GameParticipants.SingleAsync(item => item.Id == _participantId);
        participant.LifecycleState = ParticipantLifecycleState.Away;
        var returned = FoundationEntry(FinancialEntryType.Return, "plan-return");
        returned.PointQuantity = 350;
        returned.ReturnPurpose = ReturnPurpose.EarlyDeparture;
        var linked = FoundationEntry(FinancialEntryType.Adjustment, "plan-linked");
        linked.AdjustmentLinkage = AdjustmentLinkage.ReturnLinked;
        var independent = FoundationEntry(FinancialEntryType.Adjustment, "plan-independent");
        independent.ParticipantId = other;
        independent.AdjustmentLinkage = AdjustmentLinkage.Independent;
        db.FinancialEntries.AddRange(returned, linked, independent);
        db.ReturnAdjustmentLinks.Add(new ReturnAdjustmentLinkEntity
        {
            GameId = _gameId,
            ReturnEntryId = returned.Id,
            AdjustmentEntryId = linked.Id,
        });
        var proposal = new SettlementProposalEntity { Id = Guid.NewGuid(), GameId = _gameId, SourceGameVersion = 1 };
        var instruction = new SettlementInstructionEntity
        {
            Id = Guid.NewGuid(),
            GameId = _gameId,
            ProposalId = proposal.Id,
            PayerParticipantId = other,
            RecipientParticipantId = _participantId,
        };
        db.AddRange(proposal, instruction);
        var player = new UserAccountEntity { Id = Guid.NewGuid(), Issuer = Issuer, Subject = "part01-player" };
        var organizer = new UserAccountEntity { Id = Guid.NewGuid(), Issuer = Issuer, Subject = "part01-organizer" };
        db.AddRange(player, new MembershipEntity
        {
            Id = Guid.NewGuid(),
            GroupId = _groupId,
            AccountId = player.Id,
            Role = GroupRole.Player,
        }, organizer, new MembershipEntity
        {
            Id = Guid.NewGuid(),
            GroupId = _groupId,
            AccountId = organizer.Id,
            Role = GroupRole.Organizer,
            OrganizerPermissions = (long)(OrganizerPermission.AddPlayersToGames | OrganizerPermission.ReverseTransactions),
        });
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();

        var path = $"/api/v1/groups/{_groupId}/games/{_gameId}/participant-transition-plans";
        var body = new { operation = "Rejoin", participantId = _participantId, expectedVersion = 1, reason = "Synthetic reason" };
        using var client = BuyInClient();
        using var response = await client.PostAsJsonAsync(path, body);
        response.EnsureSuccessStatusCode();
        Assert.Equal("no-store", response.Headers.CacheControl!.ToString());
        var plan = JsonNode.Parse(await response.Content.ReadAsStringAsync())!;
        Assert.Equal(350, plan["restoredPoints"]!.GetValue<long>());
        var reversalIds = plan["entriesToReverse"]!.AsArray().Select(item => item!.GetValue<Guid>()).ToArray();
        Assert.Equal(new[] { returned.Id, linked.Id }.Order(), reversalIds);
        Assert.Equal(independent.Id, plan["preservedAdjustmentIds"]![0]!.GetValue<Guid>());
        Assert.Equal(instruction.Id, plan["instructionIdsToCancel"]![0]!.GetValue<Guid>());

        using var stale = await client.PostAsJsonAsync(path, new { operation = "Rejoin", participantId = _participantId, expectedVersion = 2, reason = "Synthetic reason" });
        Assert.Equal(HttpStatusCode.Conflict, stale.StatusCode);
        using var foreign = await client.PostAsJsonAsync(
            $"/api/v1/groups/{Guid.NewGuid()}/games/{_gameId}/participant-transition-plans", body);
        Assert.Equal(HttpStatusCode.NotFound, foreign.StatusCode);
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", CreateToken("part01-organizer"));
        using var adjustmentDenied = await client.PostAsJsonAsync(path, body);
        Assert.Equal(HttpStatusCode.Forbidden, adjustmentDenied.StatusCode);
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", CreateToken("part01-player"));
        using var denied = await client.PostAsJsonAsync(path, body);
        Assert.Equal(HttpStatusCode.Forbidden, denied.StatusCode);
        Assert.Equal(3, await db.FinancialEntries.CountAsync());
        Assert.Equal(1, await db.Games.Select(item => item.RowVersion).SingleAsync());
        Assert.Empty(await db.FinancialReversals.ToArrayAsync());
        Assert.Empty(await db.AuditEvents.ToArrayAsync());
        Assert.Equal(SettlementProposalStatus.Draft, (await db.SettlementProposals.SingleAsync()).Status);
    }

    [Fact]
    public async Task AdjustmentProvenanceBlocksDowngradeAndUnclassifiedRejoin()
    {
        await using var scope = _factory!.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PokerDbContext>();
        var participant = await db.GameParticipants.SingleAsync(item => item.Id == _participantId);
        participant.LifecycleState = ParticipantLifecycleState.Away;
        var returned = FoundationEntry(FinancialEntryType.Return, "unknown-return");
        returned.ReturnPurpose = ReturnPurpose.EarlyDeparture;
        var adjustment = FoundationEntry(FinancialEntryType.Adjustment, "unknown-adjustment");
        db.AddRange(returned, adjustment);
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();

        using var client = BuyInClient();
        var path = $"/api/v1/groups/{_groupId}/games/{_gameId}/participant-transition-plans";
        using var response = await client.PostAsJsonAsync(path, new
        {
            operation = "Rejoin",
            participantId = _participantId,
            expectedVersion = 1,
            reason = "Synthetic reason",
        });
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);

        await db.FinancialEntries.Where(item => item.Id == adjustment.Id)
            .ExecuteUpdateAsync(setters => setters.SetProperty(item => item.AdjustmentLinkage, AdjustmentLinkage.Independent));
        await Assert.ThrowsAnyAsync<Exception>(() =>
            db.Database.MigrateAsync("20261226150932_Part01PlanningFoundation"));
        Assert.Equal(AdjustmentLinkage.Independent,
            await db.FinancialEntries.Where(item => item.Id == adjustment.Id)
                .Select(item => item.AdjustmentLinkage).SingleAsync());
    }

    [Fact]
    public async Task RemovalWithExpenseImpactRequiresManageExpenses()
    {
        var other = await AddExpenseParticipantAsync();
        using var owner = BuyInClient();
        using var expense = ExpenseMessage("part01-expense-permission", ExpenseInput(1, other));
        (await owner.SendAsync(expense)).EnsureSuccessStatusCode();

        await using var scope = _factory!.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PokerDbContext>();
        (await db.GameParticipants.SingleAsync(item => item.Id == other)).LifecycleState = ParticipantLifecycleState.Active;
        var organizer = new UserAccountEntity { Id = Guid.NewGuid(), Issuer = Issuer, Subject = "part01-expense-organizer" };
        db.AddRange(organizer, new MembershipEntity
        {
            Id = Guid.NewGuid(),
            GroupId = _groupId,
            AccountId = organizer.Id,
            Role = GroupRole.Organizer,
            OrganizerPermissions = (long)(OrganizerPermission.AddPlayersToGames | OrganizerPermission.ReverseTransactions),
        });
        await db.SaveChangesAsync();

        var path = $"/api/v1/groups/{_groupId}/games/{_gameId}/participant-transition-plans";
        var body = new { operation = "Removal", participantId = other, expectedVersion = 2, reason = "Synthetic reason" };
        owner.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", CreateToken("part01-expense-organizer"));
        using var denied = await owner.PostAsJsonAsync(path, body);
        Assert.Equal(HttpStatusCode.Forbidden, denied.StatusCode);

        using var authorized = BuyInClient();
        using var allowed = await authorized.PostAsJsonAsync(path, body);
        allowed.EnsureSuccessStatusCode();
        var plan = JsonNode.Parse(await allowed.Content.ReadAsStringAsync())!;
        Assert.Single(plan["expensesToRedistribute"]!.AsArray());
        Assert.Equal(1, await db.FinancialEntries.CountAsync());
        Assert.Equal(2, await db.Games.Select(item => item.RowVersion).SingleAsync());
    }

    [Fact]
    public async Task ReversalHistoryIsRejectedWhenInconsistentAndInvalidReturnPurposeFailsWithoutChanges()
    {
        using var client = BuyInClient();
        using var invalidReturn = ReturnMessage("invalid-purpose",
            new ReturnRequest(_participantId, 20, null, 1, "Unknown"));
        Assert.Equal(HttpStatusCode.BadRequest, (await client.SendAsync(invalidReturn)).StatusCode);

        await using var scope = _factory!.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PokerDbContext>();
        (await db.GameParticipants.SingleAsync(item => item.Id == _participantId)).LifecycleState = ParticipantLifecycleState.Active;
        db.FinancialEntries.Add(FoundationEntry(FinancialEntryType.Reversal, "prior-reversal"));
        await db.SaveChangesAsync();

        using var response = await client.PostAsJsonAsync(
            $"/api/v1/groups/{_groupId}/games/{_gameId}/participant-transition-plans",
            new { operation = "Removal", participantId = _participantId, expectedVersion = 1, reason = "Synthetic reason" });
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(1, await db.FinancialEntries.CountAsync());
        Assert.Equal(1, await db.Games.Select(item => item.RowVersion).SingleAsync());
        Assert.Empty(await db.AuditEvents.ToArrayAsync());
    }
}
