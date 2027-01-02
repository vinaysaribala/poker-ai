using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Poker.Application.Financial;
using Poker.Domain.Authorization;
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

    [Fact]
    public async Task AdjustmentOnlyOrganizerReversesAnotherOrganizersAdjustmentAndInvalidatesPreview()
    {
        var (second, _, _) = await SeedAdjustmentScenarioAsync();
        using var owner = BuyInClient();
        using var adjustmentMessage = AdjustmentMessage("adj03-original",
            new AdjustmentRequest(_participantId, 5, "Synthetic adjustment", "Independent", null, 1));
        using var adjustmentResponse = await owner.SendAsync(adjustmentMessage);
        adjustmentResponse.EnsureSuccessStatusCode();
        var adjustment = await adjustmentResponse.Content.ReadFromJsonAsync<AdjustmentReceipt>();
        Assert.NotNull(adjustment);
        var preview = await owner.GetFromJsonAsync<AutoAdjustmentPreviewResponse>(AutoAdjustmentPath);
        Assert.NotNull(preview);
        var adjusterId = Guid.NewGuid();
        var reverseOnlyId = Guid.NewGuid();
        var proposalId = Guid.NewGuid();
        Guid buyInId;
        await using (var setupScope = _factory!.Services.CreateAsyncScope())
        {
            var db = setupScope.ServiceProvider.GetRequiredService<PokerDbContext>();
            foreach (var (id, subject, permission) in new[]
            {
                (adjusterId, "adj03-adjuster", OrganizerPermission.MakeFinancialAdjustments),
                (reverseOnlyId, "adj03-reverser", OrganizerPermission.ReverseTransactions),
            })
            {
                db.UserAccounts.Add(new UserAccountEntity { Id = id, Issuer = Issuer, Subject = subject });
                db.Memberships.Add(new MembershipEntity
                {
                    Id = Guid.NewGuid(),
                    GroupId = _groupId,
                    AccountId = id,
                    Role = GroupRole.Organizer,
                    OrganizerPermissions = (long)permission,
                });
            }
            db.SettlementProposals.Add(new SettlementProposalEntity
            {
                Id = proposalId,
                GameId = _gameId,
                SourceGameVersion = adjustment.Version,
                Status = SettlementProposalStatus.Draft,
            });
            db.SettlementInstructions.Add(new SettlementInstructionEntity
            {
                Id = Guid.NewGuid(),
                GameId = _gameId,
                ProposalId = proposalId,
                PayerParticipantId = second,
                RecipientParticipantId = _participantId,
            });
            buyInId = await db.FinancialEntries.Where(entry =>
                entry.GameId == _gameId && entry.ParticipantId == _participantId
                    && entry.EntryType == FinancialEntryType.BuyIn).Select(entry => entry.Id).SingleAsync();
            await db.SaveChangesAsync();
        }

        using var adjuster = BuyInClient();
        adjuster.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", CreateToken("adj03-adjuster"));
        using var reverser = BuyInClient();
        reverser.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", CreateToken("adj03-reverser"));
        var adjustmentLedger = await adjuster.GetFromJsonAsync<ReversalLedger>(ReversalPath);
        var reversalLedger = await reverser.GetFromJsonAsync<ReversalLedger>(ReversalPath);
        Assert.NotNull(adjustmentLedger);
        Assert.NotNull(reversalLedger);
        Assert.True(adjustmentLedger.CanReverse);
        Assert.True(adjustmentLedger.Entries.Single(entry => entry.EntryId == adjustment.EntryId).CanReverse);
        Assert.False(adjustmentLedger.Entries.Single(entry => entry.EntryId == buyInId).CanReverse);
        Assert.False(reversalLedger.Entries.Single(entry => entry.EntryId == adjustment.EntryId).CanReverse);
        Assert.True(reversalLedger.Entries.Single(entry => entry.EntryId == buyInId).CanReverse);

        var input = new ReversalRequest(_participantId, adjustment.EntryId, 2, "  Correct recount  ");
        using var deniedAdjustment = ReversalMessage("adj03-denied-adjustment", input);
        using var deniedAdjustmentResponse = await reverser.SendAsync(deniedAdjustment);
        Assert.Equal(HttpStatusCode.Forbidden, deniedAdjustmentResponse.StatusCode);
        using var deniedBuyIn = ReversalMessage("adj03-denied-buyin", input with { OriginalEntryId = buyInId });
        using var deniedBuyInResponse = await adjuster.SendAsync(deniedBuyIn);
        Assert.Equal(HttpStatusCode.Forbidden, deniedBuyInResponse.StatusCode);
        using var emptyReason = ReversalMessage("adj03-empty-reason", input with { Reason = " " });
        using var emptyReasonResponse = await adjuster.SendAsync(emptyReason);
        Assert.Equal(HttpStatusCode.BadRequest, emptyReasonResponse.StatusCode);
        using var wrongGroup = new HttpRequestMessage(HttpMethod.Post,
            $"/api/v1/groups/{Guid.NewGuid()}/games/{_gameId}/reversals")
        {
            Content = JsonContent.Create(input),
        };
        wrongGroup.Headers.Add("Idempotency-Key", "adj03-wrong-group");
        using var wrongGroupResponse = await adjuster.SendAsync(wrongGroup);
        Assert.Equal(HttpStatusCode.NotFound, wrongGroupResponse.StatusCode);

        using var reverse = ReversalMessage("adj03-reversal", input);
        using var response = await adjuster.SendAsync(reverse);
        response.EnsureSuccessStatusCode();
        var receipt = await response.Content.ReadFromJsonAsync<ReversalReceipt>();
        Assert.NotNull(receipt);
        Assert.Equal(3, receipt.Version);
        Assert.Equal("Correct recount", receipt.Reason);
        var ledger = await owner.GetFromJsonAsync<AdjustmentLedger>(AdjustmentPath);
        Assert.NotNull(ledger);
        Assert.Equal(-20, ledger.Discrepancy);
        var total = ledger.Totals.Single(item => item.ParticipantId == _participantId);
        Assert.Equal(80, total.OriginalResult);
        Assert.Equal(0, total.ActiveAdjustments);
        Assert.Equal(80, total.CorrectedResult);
        Assert.True(Assert.Single(ledger.Adjustments).Reversed);
        var history = await adjuster.GetFromJsonAsync<ReversalLedger>(ReversalPath);
        Assert.Equal(adjusterId, Assert.Single(history!.Reversals).ActorAccountId);

        var confirm = new AutoAdjustmentConfirmationRequest(preview.PreviewToken, preview.Version, "Synthetic",
            preview.Lines.Where(line => line.SignedPoints != 0)
                .Select(line => new AutoAdjustmentLink(line.ParticipantId, "Independent", null)).ToArray());
        using var stalePreview = AutoConfirmMessage("adj03-stale-preview", confirm);
        using var stalePreviewResponse = await owner.SendAsync(stalePreview);
        await AssertStaleUncommittedAsync(stalePreviewResponse);
        using var staleReversal = ReversalMessage("adj03-stale-reversal", input);
        using var staleResponse = await adjuster.SendAsync(staleReversal);
        Assert.Equal(HttpStatusCode.Conflict, staleResponse.StatusCode);
        using var problem = await staleResponse.Content.ReadFromJsonAsync<JsonDocument>();
        Assert.Equal("urn:poker-ai:reversal:stale-uncommitted", problem!.RootElement.GetProperty("type").GetString());
        using var changed = ReversalMessage("adj03-reversal", input with { Reason = "Different reason" });
        using var changedResponse = await adjuster.SendAsync(changed);
        Assert.Equal(HttpStatusCode.Conflict, changedResponse.StatusCode);

        await using (var revokeScope = _factory.Services.CreateAsyncScope())
        {
            var db = revokeScope.ServiceProvider.GetRequiredService<PokerDbContext>();
            (await db.Memberships.SingleAsync(item => item.AccountId == adjusterId)).OrganizerPermissions = 0;
            await db.SaveChangesAsync();
        }
        using var revoked = ReversalMessage("adj03-reversal", input);
        using var revokedResponse = await adjuster.SendAsync(revoked);
        Assert.Equal(HttpStatusCode.Forbidden, revokedResponse.StatusCode);
        await using (var restoreScope = _factory.Services.CreateAsyncScope())
        {
            var db = restoreScope.ServiceProvider.GetRequiredService<PokerDbContext>();
            (await db.Memberships.SingleAsync(item => item.AccountId == adjusterId)).OrganizerPermissions =
                (long)OrganizerPermission.MakeFinancialAdjustments;
            await db.SaveChangesAsync();
        }
        using var retry = ReversalMessage("adj03-reversal", input);
        using var retryResponse = await adjuster.SendAsync(retry);
        retryResponse.EnsureSuccessStatusCode();
        var repeated = await retryResponse.Content.ReadFromJsonAsync<ReversalReceipt>();
        Assert.Equal(receipt.OriginalEntryId, repeated!.OriginalEntryId);
        Assert.Equal(receipt.ReversalEntryIds, repeated.ReversalEntryIds);
        Assert.Equal(receipt.Version, repeated.Version);

        await using var verifyScope = _factory.Services.CreateAsyncScope();
        var verify = verifyScope.ServiceProvider.GetRequiredService<PokerDbContext>();
        Assert.Equal(3, (await verify.Games.SingleAsync(item => item.Id == _gameId)).RowVersion);
        Assert.Equal(2, await verify.FinancialCommands.CountAsync());
        Assert.Equal(2, await verify.AuditEvents.CountAsync());
        var audit = await verify.AuditEvents.SingleAsync(item => item.Operation == "game.financial-reversal.v1");
        Assert.Equal(adjusterId, audit.ActorAccountId);
        Assert.Equal(receipt.Version, audit.ResourceVersion);
        Assert.Equal(2, await verify.RealtimeOutbox.CountAsync());
        var notification = await verify.RealtimeOutbox.SingleAsync(item => item.ResourceVersion == receipt.Version);
        Assert.Equal(_gameId, notification.ResourceId);
        Assert.Single(await verify.FinancialReversals.ToArrayAsync());
        Assert.Equal(-5, (await verify.FinancialEntries.SingleAsync(item => item.Id == adjustment.EntryId)).PointQuantity);
        Assert.Equal(SettlementProposalStatus.Cancelled,
            (await verify.SettlementProposals.SingleAsync(item => item.Id == proposalId)).Status);
        Assert.Single(await verify.SettlementInstructions.Where(item => item.ProposalId == proposalId).ToArrayAsync());
    }

    [Fact]
    public async Task AdjustmentReversalRejectsFinalizedGameAndCompetingWritesHaveOneEffect()
    {
        await SeedAdjustmentScenarioAsync();
        using var client = BuyInClient();
        using var adjustmentMessage = AdjustmentMessage("adj03-race-original",
            new AdjustmentRequest(_participantId, 5, "Synthetic adjustment", "Independent", null, 1));
        using var adjustmentResponse = await client.SendAsync(adjustmentMessage);
        adjustmentResponse.EnsureSuccessStatusCode();
        var adjustment = await adjustmentResponse.Content.ReadFromJsonAsync<AdjustmentReceipt>();
        Assert.NotNull(adjustment);
        await using (var scope = _factory!.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<PokerDbContext>();
            (await db.Games.SingleAsync(item => item.Id == _gameId)).State = GameState.Finalized;
            await db.SaveChangesAsync();
        }
        var request = new ReversalRequest(_participantId, adjustment.EntryId, 3, "Synthetic reversal");
        using var finalized = ReversalMessage("adj03-finalized", request);
        using var finalizedResponse = await client.SendAsync(finalized);
        Assert.Equal(HttpStatusCode.Conflict, finalizedResponse.StatusCode);
        await using (var scope = _factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<PokerDbContext>();
            (await db.Games.SingleAsync(item => item.Id == _gameId)).State = GameState.Active;
            await db.SaveChangesAsync();
        }
        request = request with { ExpectedVersion = 4 };
        using var first = ReversalMessage("adj03-race-first", request);
        using var second = ReversalMessage("adj03-race-second", request);
        var responses = await Task.WhenAll(client.SendAsync(first), client.SendAsync(second));
        using (responses[0])
        using (responses[1])
        {
            Assert.Single(responses, response => response.StatusCode == HttpStatusCode.OK);
            Assert.Single(responses, response => response.StatusCode == HttpStatusCode.Conflict);
        }
        await using var verifyScope = _factory.Services.CreateAsyncScope();
        var verify = verifyScope.ServiceProvider.GetRequiredService<PokerDbContext>();
        Assert.Equal(5, (await verify.Games.SingleAsync(item => item.Id == _gameId)).RowVersion);
        Assert.Single(await verify.FinancialReversals.ToArrayAsync());
        Assert.Equal(2, await verify.FinancialCommands.CountAsync());
        Assert.Equal(2, await verify.AuditEvents.CountAsync());
        Assert.Equal(2, await verify.RealtimeOutbox.CountAsync());
    }

    [Fact]
    public async Task LinkedReturnStillRequiresBothPermissionsAndAdjustmentCanBeReversedSeparately()
    {
        var (_, _, firstReturn) = await SeedAdjustmentScenarioAsync();
        using var owner = BuyInClient();
        using var adjustmentMessage = AdjustmentMessage("adj03-linked-original",
            new AdjustmentRequest(_participantId, 5, "Synthetic", "ReturnLinked", firstReturn, 1));
        using var adjustmentResponse = await owner.SendAsync(adjustmentMessage);
        adjustmentResponse.EnsureSuccessStatusCode();
        var adjustment = await adjustmentResponse.Content.ReadFromJsonAsync<AdjustmentReceipt>();
        Assert.NotNull(adjustment);
        await using (var setupScope = _factory!.Services.CreateAsyncScope())
        {
            var db = setupScope.ServiceProvider.GetRequiredService<PokerDbContext>();
            foreach (var (subject, permission) in new[]
            {
                ("adj03-link-adjuster", OrganizerPermission.MakeFinancialAdjustments),
                ("adj03-link-reverser", OrganizerPermission.ReverseTransactions),
            })
            {
                var accountId = Guid.NewGuid();
                db.UserAccounts.Add(new UserAccountEntity { Id = accountId, Issuer = Issuer, Subject = subject });
                db.Memberships.Add(new MembershipEntity
                {
                    Id = Guid.NewGuid(),
                    GroupId = _groupId,
                    AccountId = accountId,
                    Role = GroupRole.Organizer,
                    OrganizerPermissions = (long)permission,
                });
            }
            await db.SaveChangesAsync();
        }
        using var reverser = BuyInClient();
        reverser.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", CreateToken("adj03-link-reverser"));
        var ledger = await reverser.GetFromJsonAsync<ReversalLedger>(ReversalPath);
        Assert.False(ledger!.Entries.Single(entry => entry.EntryId == firstReturn).CanReverse);
        using var forbidden = ReversalMessage("adj03-linked-return-denied",
            new ReversalRequest(_participantId, firstReturn, 2, "Synthetic"));
        using var forbiddenResponse = await reverser.SendAsync(forbidden);
        Assert.Equal(HttpStatusCode.Forbidden, forbiddenResponse.StatusCode);

        using var adjuster = BuyInClient();
        adjuster.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", CreateToken("adj03-link-adjuster"));
        using var direct = ReversalMessage("adj03-linked-direct",
            new ReversalRequest(_participantId, adjustment.EntryId, 2, "Synthetic"));
        using var directResponse = await adjuster.SendAsync(direct);
        directResponse.EnsureSuccessStatusCode();
        var after = await owner.GetFromJsonAsync<AdjustmentLedger>(AdjustmentPath);
        Assert.True(Assert.Single(after!.Adjustments).Reversed);
        Assert.Contains(after.Returns, item => item.EntryId == firstReturn);
        await using var verifyScope = _factory.Services.CreateAsyncScope();
        var verify = verifyScope.ServiceProvider.GetRequiredService<PokerDbContext>();
        Assert.Equal(adjustment.EntryId, (await verify.FinancialReversals.SingleAsync()).OriginalEntryId);
    }

    [Fact]
    public async Task DelayedAdjustmentReversalCannotCommitAfterDefinitiveStaleRetry()
    {
        await SeedAdjustmentScenarioAsync();
        using var client = BuyInClient();
        using var adjustmentMessage = AdjustmentMessage("adj03-delay-original",
            new AdjustmentRequest(_participantId, 5, "Synthetic", "Independent", null, 1));
        using var adjustmentResponse = await client.SendAsync(adjustmentMessage);
        adjustmentResponse.EnsureSuccessStatusCode();
        var adjustment = await adjustmentResponse.Content.ReadFromJsonAsync<AdjustmentReceipt>();
        Assert.NotNull(adjustment);
        var request = new ReversalRequest(_participantId, adjustment.EntryId, 2, "Synthetic reversal");
        using var delayedRequest = ReversalMessage("adj03-delayed-reversal", request);
        delayedRequest.Headers.Add("X-Test-Pause-Before-Command", "true");
        var delayed = client.SendAsync(delayedRequest);
        try
        {
            await _control.RequestPaused.Task.WaitAsync(Timeout);
            using var competing = AdjustmentMessage("adj03-delay-competing",
                new AdjustmentRequest(_participantId, 1, "Synthetic", "Independent", null, 2));
            using var competingResponse = await client.SendAsync(competing);
            competingResponse.EnsureSuccessStatusCode();
            using var retry = ReversalMessage("adj03-delayed-reversal", request);
            using var retryResponse = await client.SendAsync(retry);
            Assert.Equal(HttpStatusCode.Conflict, retryResponse.StatusCode);
            using var problem = await retryResponse.Content.ReadFromJsonAsync<JsonDocument>();
            Assert.Equal("urn:poker-ai:reversal:stale-uncommitted",
                problem!.RootElement.GetProperty("type").GetString());
            _control.ResumeRequest.TrySetResult();
            using var delayedResponse = await delayed.WaitAsync(Timeout);
            Assert.Equal(HttpStatusCode.Conflict, delayedResponse.StatusCode);
            using var delayedProblem = await delayedResponse.Content.ReadFromJsonAsync<JsonDocument>();
            Assert.Equal("urn:poker-ai:reversal:stale-uncommitted",
                delayedProblem!.RootElement.GetProperty("type").GetString());
            await using var verifyScope = _factory!.Services.CreateAsyncScope();
            var verify = verifyScope.ServiceProvider.GetRequiredService<PokerDbContext>();
            Assert.Equal(3, (await verify.Games.SingleAsync(item => item.Id == _gameId)).RowVersion);
            Assert.Equal(2, await verify.FinancialCommands.CountAsync());
            Assert.Empty(await verify.FinancialReversals.ToArrayAsync());
            Assert.Equal(2, await verify.AuditEvents.CountAsync());
            Assert.Equal(2, await verify.RealtimeOutbox.CountAsync());
        }
        finally
        {
            _control.ResumeRequest.TrySetResult();
        }
    }

    [Fact]
    public async Task LostCommittedAdjustmentReversalReplaysAfterAnotherWrite()
    {
        await SeedAdjustmentScenarioAsync();
        using var client = BuyInClient();
        using var adjustmentMessage = AdjustmentMessage("adj03-lost-original",
            new AdjustmentRequest(_participantId, 5, "Synthetic", "Independent", null, 1));
        using var adjustmentResponse = await client.SendAsync(adjustmentMessage);
        adjustmentResponse.EnsureSuccessStatusCode();
        var adjustment = await adjustmentResponse.Content.ReadFromJsonAsync<AdjustmentReceipt>();
        Assert.NotNull(adjustment);
        var request = new ReversalRequest(_participantId, adjustment.EntryId, 2, "Synthetic reversal");
        using var first = ReversalMessage("adj03-lost-reversal", request);
        first.Headers.Add("X-Test-Lose-Response", "true");
        var lost = client.SendAsync(first);
        try
        {
            await _control.Committed.Task.WaitAsync(Timeout);
            _control.AbortResponse.TrySetResult();
            await Assert.ThrowsAsync<HttpRequestException>(async () => await lost.WaitAsync(Timeout));
            using var competing = AdjustmentMessage("adj03-after-lost",
                new AdjustmentRequest(_participantId, 5, "Synthetic", "Independent", null, 3));
            using var competingResponse = await client.SendAsync(competing);
            competingResponse.EnsureSuccessStatusCode();
            using var retry = ReversalMessage("adj03-lost-reversal", request);
            using var response = await client.SendAsync(retry);
            response.EnsureSuccessStatusCode();
            var receipt = await response.Content.ReadFromJsonAsync<ReversalReceipt>();
            Assert.Equal(3, receipt!.Version);
            Assert.Equal(adjustment.EntryId, receipt.OriginalEntryId);
            await using var verifyScope = _factory!.Services.CreateAsyncScope();
            var verify = verifyScope.ServiceProvider.GetRequiredService<PokerDbContext>();
            Assert.Equal(4, (await verify.Games.SingleAsync(item => item.Id == _gameId)).RowVersion);
            Assert.Equal(3, await verify.FinancialCommands.CountAsync());
            Assert.Single(await verify.FinancialReversals.ToArrayAsync());
            Assert.Equal(3, await verify.AuditEvents.CountAsync());
            Assert.Equal(3, await verify.RealtimeOutbox.CountAsync());
        }
        finally
        {
            _control.AbortResponse.TrySetResult();
        }
    }

    private HttpRequestMessage ReversalMessage(string key, ReversalRequest request)
    {
        var message = new HttpRequestMessage(HttpMethod.Post, ReversalPath)
        {
            Content = JsonContent.Create(request),
        };
        message.Headers.Add("Idempotency-Key", key);
        return message;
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
