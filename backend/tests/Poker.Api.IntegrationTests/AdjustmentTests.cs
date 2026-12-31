using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using Poker.Application.Authorization;
using Poker.Application.Financial;
using Poker.Domain.Authorization;
using Poker.Domain.Financial;
using Poker.Infrastructure.Persistence;
using Poker.Infrastructure.Persistence.Entities;

namespace Poker.Api.IntegrationTests;

public class AdjustmentRulesTests
{
    [Theory]
    [InlineData(-20, 80, 280, 0, 5, -5)]
    [InlineData(20, -80, 120, 0, 5, 5)]
    [InlineData(-20, 5, 205, 0, 5, -5)]
    [InlineData(20, -5, 195, 0, 5, 5)]
    public void DerivesDirectionAndAllowsBreakEven(
        long discrepancy, long result, long returned, long adjustments, long points, long expected)
    {
        Assert.Equal(expected, AdjustmentRules.Resolve(discrepancy, result, returned, adjustments, points));
    }

    [Theory]
    [InlineData(-20, 5, 205, 0, 6)]
    [InlineData(20, -5, 195, 0, 6)]
    [InlineData(-4, 80, 280, 0, 5)]
    [InlineData(4, -80, 120, 0, 5)]
    [InlineData(-20, -80, 120, 0, 1)]
    [InlineData(20, 80, 280, 0, 1)]
    [InlineData(0, -80, 120, 0, 1)]
    [InlineData(20, -80, 120, 0, 0)]
    public void RejectsWrongSideAndExcessMagnitude(
        long discrepancy, long result, long returned, long adjustments, long points)
    {
        Assert.Throws<AdjustmentValidationException>(() =>
            AdjustmentRules.Resolve(discrepancy, result, returned, adjustments, points));
    }
}

public class AutoAdjustmentTests
{
    [Fact]
    public void PreviewFingerprintBindsEveryReviewedFieldAndLineOrder()
    {
        var first = new AutoAdjustmentLine(Guid.NewGuid(), 3, -1, 2);
        var second = new AutoAdjustmentLine(Guid.NewGuid(), -2, 0, -2);
        var preview = new AutoAdjustmentPreview(1, -1, [first, second]);
        var original = AutoAdjustmentPreviewFingerprint.Create(preview);
        var changed = new[]
        {
            preview with { Version = 2 },
            preview with { Discrepancy = -2 },
            preview with { Lines = [first with { ParticipantId = Guid.NewGuid() }, second] },
            preview with { Lines = [first with { CurrentPoints = 4 }, second] },
            preview with { Lines = [first with { SignedPoints = -2 }, second] },
            preview with { Lines = [first with { ProjectedPoints = 1 }, second] },
            preview with { Lines = [first, second with { CurrentPoints = -3 }] },
            preview with { Lines = [first, second with { ProjectedPoints = -3 }] },
            preview with { Lines = [second, first] },
            preview with { Lines = [first] },
        };
        Assert.All(changed, item => Assert.NotEqual(original, AutoAdjustmentPreviewFingerprint.Create(item)));
        Assert.Equal(original, AutoAdjustmentPreviewFingerprint.Create(preview));
    }

    [Fact]
    public void UsesCorrectedResultsAndJoinOrderForRounding()
    {
        var ids = Enumerable.Range(0, 4).Select(_ => Guid.NewGuid()).ToArray();
        var result = AutoAdjustment.Calculate(
        [
            new(ids[0], 560), new(ids[1], 300), new(ids[2], 100), new(ids[3], -900),
        ], -60);
        Assert.Equal(new long[] { -35, -19, -6, 0 }, result.Select(item => item.SignedPoints));
        Assert.Equal(new long[] { 525, 281, 94, -900 }, result.Select(item => item.ProjectedPoints));

        result = AutoAdjustment.Calculate(
        [
            new(ids[0], -1), new(ids[1], -1), new(ids[2], 1),
        ], 1);
        Assert.Equal(new long[] { 1, 0, 0 }, result.Select(item => item.SignedPoints));
    }

    [Fact]
    public void ReconcilesAllSmallVectorsWithoutCrossingBreakEven()
    {
        var ids = Enumerable.Range(0, 4).Select(_ => Guid.NewGuid()).ToArray();
        for (var a = -5; a <= 5; a++)
            for (var b = -5; b <= 5; b++)
                for (var c = -5; c <= 5; c++)
                    for (var d = -5; d <= 5; d++)
                    {
                        long[] points = [a, b, c, d];
                        var discrepancy = -points.Sum();
                        var result = AutoAdjustment.Calculate(
                            points.Select((value, index) => new AutoAdjustmentInput(ids[index], value)).ToArray(), discrepancy);
                        Assert.Equal(discrepancy, result.Sum(item => item.SignedPoints));
                        Assert.Equal(0, result.Sum(item => item.ProjectedPoints));
                        for (var index = 0; index < points.Length; index++)
                        {
                            var line = result[index];
                            Assert.Equal(points[index] + line.SignedPoints, line.ProjectedPoints);
                            Assert.True(points[index] >= 0 ? line.ProjectedPoints >= 0 : line.ProjectedPoints <= 0);
                            Assert.True(discrepancy < 0
                                ? line.SignedPoints <= 0 && (line.SignedPoints == 0 || points[index] > 0)
                                : line.SignedPoints >= 0 && (line.SignedPoints == 0 || points[index] < 0));
                        }
                    }
    }

    [Fact]
    public void RejectsInconsistentDiscrepancyAndUsesWideArithmetic()
    {
        var first = Guid.NewGuid();
        var second = Guid.NewGuid();
        Assert.Throws<AdjustmentValidationException>(() =>
            AutoAdjustment.Calculate([new(first, 10), new(second, -5)], -4));
        var result = AutoAdjustment.Calculate(
            [new(first, 9_000_000_000_000_000), new(second, -8_000_000_000_000_000)],
            -1_000_000_000_000_000);
        Assert.Equal(-1_000_000_000_000_000, result[0].SignedPoints);
    }
}

public sealed partial class FinancialCommandEndToEndTests
{
    private string AdjustmentPath => $"/api/v1/groups/{_groupId}/games/{_gameId}/adjustments";
    private string AutoAdjustmentPath => AdjustmentPath + "/auto-preview";
    private string AutoConfirmPath => AdjustmentPath + "/auto-confirm";

    private HttpRequestMessage AdjustmentMessage(string key, AdjustmentRequest request)
    {
        var message = new HttpRequestMessage(HttpMethod.Post, AdjustmentPath)
        {
            Content = JsonContent.Create(request),
        };
        message.Headers.Add("Idempotency-Key", key);
        return message;
    }

    private HttpRequestMessage AutoConfirmMessage(string key, AutoAdjustmentConfirmationRequest request)
    {
        var message = new HttpRequestMessage(HttpMethod.Post, AutoConfirmPath)
        {
            Content = JsonContent.Create(request),
        };
        message.Headers.Add("Idempotency-Key", key);
        return message;
    }

    private static async Task AssertStaleUncommittedAsync(HttpResponseMessage response)
    {
        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType!.MediaType);
        using var problem = await response.Content.ReadFromJsonAsync<JsonDocument>();
        Assert.Equal("urn:poker-ai:adjustment:stale-uncommitted",
            problem!.RootElement.GetProperty("type").GetString());
    }

    private async Task<(Guid second, Guid third, Guid firstReturn)> SeedAdjustmentScenarioAsync(bool shortage = false)
    {
        var second = await AddExpenseParticipantAsync();
        var third = await AddExpenseParticipantAsync(3);
        var ids = new[] { _participantId, second, third };
        var returns = shortage ? new long[] { 120, 160, 300 } : new long[] { 280, 240, 100 };
        var firstReturn = Guid.Empty;
        await using var scope = _factory!.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PokerDbContext>();
        for (var index = 0; index < ids.Length; index++)
        {
            var returnId = Guid.NewGuid();
            if (index == 0) firstReturn = returnId;
            db.FinancialEntries.AddRange(
                new FinancialEntryEntity
                {
                    Id = Guid.NewGuid(),
                    GameId = _gameId,
                    ParticipantId = ids[index],
                    ActorAccountId = _ownerId,
                    EntryType = FinancialEntryType.BuyIn,
                    PointQuantity = 200,
                    IdempotencyKey = $"adj-buy-{index}",
                    CorrelationId = "synthetic-adjustment",
                    RecordedAt = DateTimeOffset.UtcNow,
                },
                new FinancialEntryEntity
                {
                    Id = returnId,
                    GameId = _gameId,
                    ParticipantId = ids[index],
                    ActorAccountId = _ownerId,
                    EntryType = FinancialEntryType.Return,
                    PointQuantity = returns[index],
                    ReturnPurpose = ReturnPurpose.Other,
                    IdempotencyKey = $"adj-return-{index}",
                    CorrelationId = "synthetic-adjustment",
                    RecordedAt = DateTimeOffset.UtcNow,
                });
        }
        await db.SaveChangesAsync();
        return (second, third, firstReturn);
    }

    [Fact]
    public async Task AutoPreviewUsesCurrentLedgerAndDoesNotWrite()
    {
        var (second, third, _) = await SeedAdjustmentScenarioAsync();
        using var client = BuyInClient();
        using var manual = AdjustmentMessage("preview-manual",
            new AdjustmentRequest(_participantId, 5, "Synthetic", "Independent", null, 1));
        using var manualResponse = await client.SendAsync(manual);
        manualResponse.EnsureSuccessStatusCode();

        using var response = await client.GetAsync(AutoAdjustmentPath);
        response.EnsureSuccessStatusCode();
        Assert.Contains("no-store", response.Headers.CacheControl!.ToString());
        var preview = await response.Content.ReadFromJsonAsync<AutoAdjustmentPreview>();
        Assert.NotNull(preview);
        Assert.Equal(2, preview.Version);
        Assert.Equal(-15, preview.Discrepancy);
        Assert.Equal(new[] { _participantId, second, third }, preview.Lines.Select(item => item.ParticipantId));
        Assert.Equal(new long[] { -10, -5, 0 }, preview.Lines.Select(item => item.SignedPoints));
        Assert.Equal(new long[] { 65, 35, -100 }, preview.Lines.Select(item => item.ProjectedPoints));

        await using var scope = _factory!.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PokerDbContext>();
        Assert.Equal(2, (await db.Games.SingleAsync(item => item.Id == _gameId)).RowVersion);
        Assert.Equal(1, await db.FinancialEntries.CountAsync(item => item.EntryType == FinancialEntryType.Adjustment));
        Assert.Equal(1, await db.FinancialCommands.CountAsync());
        Assert.Equal(1, await db.AuditEvents.CountAsync());
        Assert.Equal(1, await db.RealtimeOutbox.CountAsync());
    }

    [Fact]
    public async Task AutoPreviewRejectsMissingReturnsWithoutWriting()
    {
        await AddExpenseParticipantAsync();
        using var client = BuyInClient();
        using var response = await client.GetAsync(AutoAdjustmentPath);
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        await using var scope = _factory!.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PokerDbContext>();
        Assert.Empty(await db.FinancialCommands.ToArrayAsync());
        Assert.Empty(await db.AuditEvents.ToArrayAsync());
        Assert.Empty(await db.RealtimeOutbox.ToArrayAsync());
    }

    [Fact]
    public async Task AutoPreviewCreditsLossesAfterManualCorrection()
    {
        var (second, _, _) = await SeedAdjustmentScenarioAsync(shortage: true);
        using var client = BuyInClient();
        using var manual = AdjustmentMessage("preview-credit-manual",
            new AdjustmentRequest(_participantId, 5, "Synthetic", "Independent", null, 1));
        using var manualResponse = await client.SendAsync(manual);
        manualResponse.EnsureSuccessStatusCode();
        var preview = await client.GetFromJsonAsync<AutoAdjustmentPreview>(AutoAdjustmentPath);
        Assert.NotNull(preview);
        Assert.Equal(15, preview.Discrepancy);
        Assert.Equal(10, preview.Lines.Single(item => item.ParticipantId == _participantId).SignedPoints);
        Assert.Equal(5, preview.Lines.Single(item => item.ParticipantId == second).SignedPoints);
        Assert.Equal(new long[] { -65, -35, 100 }, preview.Lines.Select(item => item.ProjectedPoints));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task AutoConfirmationCommitsReviewedT13AtomicallyAndReplays(bool shortage)
    {
        var (second, _, firstReturn) = await SeedAdjustmentScenarioAsync(shortage);
        using var client = BuyInClient();
        using var manual = AdjustmentMessage("confirm-t13-manual",
            new AdjustmentRequest(_participantId, 5, "Synthetic manual", "Independent", null, 1));
        using var manualResponse = await client.SendAsync(manual);
        manualResponse.EnsureSuccessStatusCode();
        var preview = await client.GetFromJsonAsync<AutoAdjustmentPreviewResponse>(AutoAdjustmentPath);
        Assert.NotNull(preview);
        var request = new AutoAdjustmentConfirmationRequest(preview.PreviewToken, preview.Version, "Synthetic review",
        [
            new(_participantId, "ReturnLinked", firstReturn),
            new(second, "Independent", null),
        ]);
        using var first = AutoConfirmMessage("confirm-t13", request);
        using var response = await client.SendAsync(first);
        response.EnsureSuccessStatusCode();
        var receipt = await response.Content.ReadFromJsonAsync<AutoAdjustmentReceipt>();
        Assert.NotNull(receipt);
        Assert.Equal(3, receipt.Version);
        Assert.Equal(shortage ? 10 : -10, receipt.Adjustments.Single(item => item.ParticipantId == _participantId).SignedPoints);
        Assert.Equal(shortage ? 5 : -5, receipt.Adjustments.Single(item => item.ParticipantId == second).SignedPoints);
        Assert.All(receipt.Adjustments, item => Assert.Equal("Synthetic review", item.Reason));
        using var retry = AutoConfirmMessage("confirm-t13", request);
        using var replay = await client.SendAsync(retry);
        Assert.Equal(HttpStatusCode.OK, replay.StatusCode);
        Assert.Equal(await response.Content.ReadAsStringAsync(), await replay.Content.ReadAsStringAsync());
        using var changed = AutoConfirmMessage("confirm-t13", request with { Reason = "Different" });
        using var conflict = await client.SendAsync(changed);
        Assert.Equal(HttpStatusCode.Conflict, conflict.StatusCode);
        var ledger = await client.GetFromJsonAsync<AdjustmentLedger>(AdjustmentPath);
        Assert.Equal(0, ledger!.Discrepancy);
        Assert.Equal(3, ledger.Adjustments.Count);

        await using var scope = _factory!.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PokerDbContext>();
        Assert.Equal(3, (await db.Games.SingleAsync(item => item.Id == _gameId)).RowVersion);
        Assert.Equal(2, await db.FinancialCommands.CountAsync());
        Assert.Equal(2, await db.AuditEvents.CountAsync());
        Assert.Equal(2, await db.RealtimeOutbox.CountAsync());
        Assert.Single(await db.ReturnAdjustmentLinks.ToArrayAsync());
    }

    [Theory]
    [InlineData(30, false)]
    [InlineData(201, false)]
    [InlineData(1000, false)]
    [InlineData(1000, true)]
    public async Task AutoConfirmationUsesBoundedPreviewForLargeRosters(int participantCount, bool dense)
    {
        var participants = new List<Guid> { _participantId };
        await using (var seedScope = _factory!.Services.CreateAsyncScope())
        {
            var db = seedScope.ServiceProvider.GetRequiredService<PokerDbContext>();
            for (var order = 2; order <= participantCount; order++)
            {
                var profile = new ProfileEntity
                {
                    Id = Guid.NewGuid(),
                    GroupId = _groupId,
                    DisplayName = "Synthetic participant",
                    Version = 1,
                };
                var participant = new GameParticipantEntity
                {
                    Id = Guid.NewGuid(),
                    GroupId = _groupId,
                    GameId = _gameId,
                    ProfileId = profile.Id,
                    JoinOrder = order,
                };
                participants.Add(participant.Id);
                db.AddRange(profile, participant);
            }
            for (var index = 0; index < participants.Count; index++)
            {
                var result = dense
                    ? index == participantCount - 1 ? -(participantCount - 1) : 2
                    : index == 0 ? 2 : index == 1 ? -1 : 0;
                db.FinancialEntries.AddRange(
                    new FinancialEntryEntity
                    {
                        Id = Guid.NewGuid(),
                        GameId = _gameId,
                        ParticipantId = participants[index],
                        ActorAccountId = _ownerId,
                        EntryType = FinancialEntryType.BuyIn,
                        PointQuantity = participantCount + 1,
                        IdempotencyKey = $"proof-buy-{index}",
                        CorrelationId = "synthetic-proof",
                        RecordedAt = DateTimeOffset.UtcNow,
                    },
                    new FinancialEntryEntity
                    {
                        Id = Guid.NewGuid(),
                        GameId = _gameId,
                        ParticipantId = participants[index],
                        ActorAccountId = _ownerId,
                        EntryType = FinancialEntryType.Return,
                        PointQuantity = participantCount + 1 + result,
                        ReturnPurpose = ReturnPurpose.Other,
                        IdempotencyKey = $"proof-return-{index}",
                        CorrelationId = "synthetic-proof",
                        RecordedAt = DateTimeOffset.UtcNow,
                    });
            }
            await db.SaveChangesAsync();
        }

        using var client = BuyInClient();
        var preview = await client.GetFromJsonAsync<AutoAdjustmentPreviewResponse>(AutoAdjustmentPath);
        Assert.NotNull(preview);
        Assert.Equal(participantCount, preview.Lines.Count);
        Assert.StartsWith("v2.", preview.PreviewToken);
        Assert.InRange(preview.PreviewToken.Length, 1, 1024);
        var affected = preview.Lines.Where(line => line.SignedPoints != 0).ToArray();
        Assert.Equal(dense ? participantCount - 1 : 1, affected.Length);
        Assert.All(affected, line => Assert.Equal(-1, line.SignedPoints));
        var request = new AutoAdjustmentConfirmationRequest(preview.PreviewToken, preview.Version, "Synthetic review",
            affected.Select(line => new AutoAdjustmentLink(line.ParticipantId, "Independent", null)).ToArray());
        using var first = AutoConfirmMessage("bounded-preview", request);
        using var confirmation = await client.SendAsync(first);
        confirmation.EnsureSuccessStatusCode();
        var receipt = await confirmation.Content.ReadFromJsonAsync<AutoAdjustmentReceipt>();
        Assert.NotNull(receipt);
        Assert.Equal(affected.Length, receipt.Adjustments.Count);
        using var retry = AutoConfirmMessage("bounded-preview", request);
        using var replay = await client.SendAsync(retry);
        replay.EnsureSuccessStatusCode();
        Assert.Equal(await confirmation.Content.ReadAsStringAsync(), await replay.Content.ReadAsStringAsync());
        await using var verifyScope = _factory.Services.CreateAsyncScope();
        var verifyDb = verifyScope.ServiceProvider.GetRequiredService<PokerDbContext>();
        Assert.Equal(affected.Length, await verifyDb.FinancialEntries.CountAsync(
            item => item.EntryType == FinancialEntryType.Adjustment));
        Assert.Single(await verifyDb.FinancialCommands.ToArrayAsync());
        Assert.Single(await verifyDb.AuditEvents.ToArrayAsync());
        Assert.Single(await verifyDb.RealtimeOutbox.ToArrayAsync());
    }

    [Fact]
    public async Task AutoConfirmationAcceptsAndReplaysLegacyPreviewToken()
    {
        var (second, _, _) = await SeedAdjustmentScenarioAsync();
        using var client = BuyInClient();
        var preview = await client.GetFromJsonAsync<AutoAdjustmentPreviewResponse>(AutoAdjustmentPath);
        Assert.NotNull(preview);
        var oldProof = new
        {
            Actor = new ActorIdentity(Issuer, OwnerSubject),
            GroupId = _groupId,
            GameId = _gameId,
            Preview = new AutoAdjustmentPreview(preview.Version, preview.Discrepancy, preview.Lines),
        };
        var protector = _factory!.Services.GetRequiredService<IDataProtectionProvider>()
            .CreateProtector("PokerAi.AutoAdjustmentPreview.v1");
        var request = new AutoAdjustmentConfirmationRequest(
            protector.Protect(JsonSerializer.Serialize(oldProof)), preview.Version, "Synthetic",
            [new(_participantId, "Independent", null), new(second, "Independent", null)]);
        using var first = AutoConfirmMessage("legacy-proof", request);
        using var confirmation = await client.SendAsync(first);
        confirmation.EnsureSuccessStatusCode();
        using var retry = AutoConfirmMessage("legacy-proof", request);
        using var replay = await client.SendAsync(retry);
        replay.EnsureSuccessStatusCode();
        Assert.Equal(await confirmation.Content.ReadAsStringAsync(), await replay.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task LostAutoConfirmationReplaysWithUnreadableProofOnlyForAuthorizedExactRequest()
    {
        var (second, _, _) = await SeedAdjustmentScenarioAsync();
        await using (var setupScope = _factory!.Services.CreateAsyncScope())
        {
            var db = setupScope.ServiceProvider.GetRequiredService<PokerDbContext>();
            var other = new UserAccountEntity { Id = Guid.NewGuid(), Issuer = Issuer, Subject = "retry-other-organizer" };
            db.UserAccounts.Add(other);
            db.Memberships.Add(new MembershipEntity
            {
                Id = Guid.NewGuid(),
                GroupId = _groupId,
                AccountId = other.Id,
                Role = GroupRole.Organizer,
                OrganizerPermissions = (long)OrganizerPermission.MakeFinancialAdjustments,
            });
            await db.SaveChangesAsync();
        }

        var otherProtection = new EphemeralDataProtectionProvider();
        await using var otherFactory = _factory.WithWebHostBuilder(builder =>
            builder.ConfigureTestServices(services =>
                services.AddSingleton<IDataProtectionProvider>(otherProtection)));
        using var owner = BuyInClient();
        using var otherReader = InvitationClient(otherFactory);
        var preview = await owner.GetFromJsonAsync<AutoAdjustmentPreviewResponse>(AutoAdjustmentPath);
        Assert.NotNull(preview);
        Assert.Throws<CryptographicException>(() =>
            otherProtection.CreateProtector("PokerAi.AutoAdjustmentPreview.v2")
                .Unprotect(preview.PreviewToken["v2.".Length..]));
        var request = new AutoAdjustmentConfirmationRequest(preview.PreviewToken, preview.Version, "Synthetic review",
        [
            new(_participantId, "Independent", null),
            new(second, "Independent", null),
        ]);
        using (var invalid = AutoConfirmMessage("unreadable-retry", request))
        using (var invalidResponse = await otherReader.SendAsync(invalid))
            Assert.Equal(HttpStatusCode.BadRequest, invalidResponse.StatusCode);

        await using (var verifyScope = _factory.Services.CreateAsyncScope())
        {
            var db = verifyScope.ServiceProvider.GetRequiredService<PokerDbContext>();
            Assert.Equal(1, (await db.Games.SingleAsync(item => item.Id == _gameId)).RowVersion);
            Assert.Empty(await db.FinancialCommands.ToArrayAsync());
            Assert.Empty(await db.AuditEvents.ToArrayAsync());
            Assert.Empty(await db.RealtimeOutbox.ToArrayAsync());
        }

        using var first = AutoConfirmMessage("unreadable-retry", request);
        first.Headers.Add("X-Test-Lose-Response", "true");
        var lostResponse = owner.SendAsync(first);
        try
        {
            await _control.Committed.Task.WaitAsync(Timeout);
            _control.AbortResponse.TrySetResult();
            await Assert.ThrowsAsync<HttpRequestException>(async () => await lostResponse.WaitAsync(Timeout));

            using (var changed = AutoConfirmMessage("unreadable-retry", request with { Reason = "Different" }))
            using (var changedResponse = await otherReader.SendAsync(changed))
                Assert.Equal(HttpStatusCode.BadRequest, changedResponse.StatusCode);

            using (var wrongActor = InvitationClient(otherFactory, "retry-other-organizer"))
            using (var wrongActorRequest = AutoConfirmMessage("unreadable-retry", request))
            using (var wrongActorResponse = await wrongActor.SendAsync(wrongActorRequest))
                await AssertStaleUncommittedAsync(wrongActorResponse);

            await using (var scope = _factory.Services.CreateAsyncScope())
            {
                var db = scope.ServiceProvider.GetRequiredService<PokerDbContext>();
                var membership = await db.Memberships.SingleAsync(item =>
                    item.GroupId == _groupId && item.AccountId == _ownerId);
                membership.RevokedAt = DateTimeOffset.UtcNow;
                await db.SaveChangesAsync();
            }
            using (var revoked = AutoConfirmMessage("unreadable-retry", request))
            using (var revokedResponse = await otherReader.SendAsync(revoked))
                Assert.Equal(HttpStatusCode.BadRequest, revokedResponse.StatusCode);
            await using (var scope = _factory.Services.CreateAsyncScope())
            {
                var db = scope.ServiceProvider.GetRequiredService<PokerDbContext>();
                var membership = await db.Memberships.SingleAsync(item =>
                    item.GroupId == _groupId && item.AccountId == _ownerId);
                membership.RevokedAt = null;
                await db.SaveChangesAsync();
            }

            using var retry = AutoConfirmMessage("unreadable-retry", request);
            using var replay = await otherReader.SendAsync(retry);
            replay.EnsureSuccessStatusCode();
            var replayBody = await replay.Content.ReadAsStringAsync();
            using var originalReaderRetry = AutoConfirmMessage("unreadable-retry", request);
            using var originalReaderReplay = await owner.SendAsync(originalReaderRetry);
            originalReaderReplay.EnsureSuccessStatusCode();
            Assert.Equal(replayBody, await originalReaderReplay.Content.ReadAsStringAsync());

            await using var verifyScope = _factory.Services.CreateAsyncScope();
            var verifyDb = verifyScope.ServiceProvider.GetRequiredService<PokerDbContext>();
            Assert.Equal(2, (await verifyDb.Games.SingleAsync(item => item.Id == _gameId)).RowVersion);
            Assert.Equal(2, await verifyDb.FinancialEntries.CountAsync(item => item.EntryType == FinancialEntryType.Adjustment));
            Assert.Single(await verifyDb.FinancialCommands.ToArrayAsync());
            Assert.Single(await verifyDb.AuditEvents.ToArrayAsync());
            Assert.Single(await verifyDb.RealtimeOutbox.ToArrayAsync());
        }
        finally
        {
            _control.AbortResponse.TrySetResult();
        }
    }

    [Fact]
    public async Task AutoConfirmationRejectsChangedReviewedPreviewWithoutWrites()
    {
        var (second, _, _) = await SeedAdjustmentScenarioAsync();
        using var client = BuyInClient();
        var preview = await client.GetFromJsonAsync<AutoAdjustmentPreviewResponse>(AutoAdjustmentPath);
        Assert.NotNull(preview);
        await using (var scope = _factory!.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<PokerDbContext>();
            await db.Database.ExecuteSqlInterpolatedAsync(
                $"UPDATE financial_entries SET \"PointQuantity\" = 281 WHERE \"GameId\" = {_gameId} AND \"ParticipantId\" = {_participantId} AND \"EntryType\" = 1");
        }
        var request = new AutoAdjustmentConfirmationRequest(preview.PreviewToken, preview.Version, "Synthetic",
            [new(_participantId, "Independent", null), new(second, "Independent", null)]);
        using var message = AutoConfirmMessage("changed-preview", request);
        using var response = await client.SendAsync(message);
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        await using var verifyScope = _factory!.Services.CreateAsyncScope();
        var verifyDb = verifyScope.ServiceProvider.GetRequiredService<PokerDbContext>();
        Assert.Equal(preview.Version, (await verifyDb.Games.SingleAsync(item => item.Id == _gameId)).RowVersion);
        Assert.Empty(await verifyDb.FinancialEntries.Where(item => item.EntryType == FinancialEntryType.Adjustment).ToArrayAsync());
        Assert.Empty(await verifyDb.FinancialCommands.ToArrayAsync());
        Assert.Empty(await verifyDb.AuditEvents.ToArrayAsync());
        Assert.Empty(await verifyDb.RealtimeOutbox.ToArrayAsync());
    }

    [Fact]
    public async Task AutoConfirmationRejectsWrongScopeVersionAndAlteredToken()
    {
        var (second, _, _) = await SeedAdjustmentScenarioAsync();
        using var client = BuyInClient();
        var preview = await client.GetFromJsonAsync<AutoAdjustmentPreviewResponse>(AutoAdjustmentPath);
        Assert.NotNull(preview);
        var request = new AutoAdjustmentConfirmationRequest(preview.PreviewToken, preview.Version, "Synthetic",
            [new(_participantId, "Independent", null), new(second, "Independent", null)]);
        foreach (var (groupId, gameId) in new[] { (Guid.NewGuid(), _gameId), (_groupId, Guid.NewGuid()) })
        {
            using var wrongScope = new HttpRequestMessage(HttpMethod.Post,
                $"/api/v1/groups/{groupId}/games/{gameId}/adjustments/auto-confirm")
            {
                Content = JsonContent.Create(request),
            };
            wrongScope.Headers.Add("Idempotency-Key", "wrong-scope");
            using var wrongScopeResponse = await client.SendAsync(wrongScope);
            Assert.Equal(HttpStatusCode.BadRequest, wrongScopeResponse.StatusCode);
        }
        using var wrongVersion = AutoConfirmMessage("wrong-version", request with { ExpectedVersion = preview.Version + 1 });
        using var wrongVersionResponse = await client.SendAsync(wrongVersion);
        Assert.Equal(HttpStatusCode.BadRequest, wrongVersionResponse.StatusCode);
        var index = preview.PreviewToken.Length / 2;
        var replacement = preview.PreviewToken[index] == 'A' ? 'B' : 'A';
        var altered = preview.PreviewToken[..index] + replacement + preview.PreviewToken[(index + 1)..];
        using var tampered = AutoConfirmMessage("altered-proof", request with { PreviewToken = altered });
        using var tamperedResponse = await client.SendAsync(tampered);
        Assert.Equal(HttpStatusCode.BadRequest, tamperedResponse.StatusCode);
        foreach (var invalid in new[] { "v2.", "v2.%%%!!!" })
        {
            using var invalidMessage = AutoConfirmMessage("malformed-proof", request with { PreviewToken = invalid });
            using var invalidResponse = await client.SendAsync(invalidMessage);
            Assert.Equal(HttpStatusCode.BadRequest, invalidResponse.StatusCode);
        }
        using var oversized = AutoConfirmMessage("oversized-proof", request with { PreviewToken = "v2." + new string('A', 1024) });
        using var oversizedResponse = await client.SendAsync(oversized);
        Assert.Equal(HttpStatusCode.BadRequest, oversizedResponse.StatusCode);
        await using var scope = _factory!.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PokerDbContext>();
        Assert.Empty(await db.FinancialCommands.ToArrayAsync());
        Assert.Empty(await db.AuditEvents.ToArrayAsync());
        Assert.Empty(await db.RealtimeOutbox.ToArrayAsync());
    }

    [Theory]
    [InlineData(30)]
    [InlineData(201)]
    public async Task AutoConfirmationReplaysLargeBatchWithMaximumNonAsciiReason(int participantCount)
    {
        var participants = new List<Guid> { _participantId };
        for (var order = 2; order <= participantCount; order++)
            participants.Add(await AddExpenseParticipantAsync(order));
        var returnIds = new Dictionary<Guid, Guid>();
        await using (var seedScope = _factory!.Services.CreateAsyncScope())
        {
            var db = seedScope.ServiceProvider.GetRequiredService<PokerDbContext>();
            for (var index = 0; index < participants.Count; index++)
            {
                var participant = participants[index];
                var returnId = Guid.NewGuid();
                returnIds.Add(participant, returnId);
                db.FinancialEntries.AddRange(
                    new FinancialEntryEntity
                    {
                        Id = Guid.NewGuid(),
                        GameId = _gameId,
                        ParticipantId = participant,
                        ActorAccountId = _ownerId,
                        EntryType = FinancialEntryType.BuyIn,
                        PointQuantity = 1000,
                        IdempotencyKey = $"large-buy-{index}",
                        CorrelationId = "synthetic-large-adjustment",
                        RecordedAt = DateTimeOffset.UtcNow,
                    },
                    new FinancialEntryEntity
                    {
                        Id = returnId,
                        GameId = _gameId,
                        ParticipantId = participant,
                        ActorAccountId = _ownerId,
                        EntryType = FinancialEntryType.Return,
                        PointQuantity = index == participantCount - 1
                            ? 1000 - 2 * (participantCount - 1) : 1003,
                        ReturnPurpose = ReturnPurpose.Other,
                        IdempotencyKey = $"large-return-{index}",
                        CorrelationId = "synthetic-large-adjustment",
                        RecordedAt = DateTimeOffset.UtcNow,
                    });
            }
            await db.SaveChangesAsync();
        }

        using var client = BuyInClient();
        var preview = await client.GetFromJsonAsync<AutoAdjustmentPreviewResponse>(AutoAdjustmentPath);
        Assert.NotNull(preview);
        Assert.Equal(-(participantCount - 1), preview.Discrepancy);
        var reason = new string('\u4e00', 500);
        var links = preview.Lines.Where(line => line.SignedPoints != 0)
            .Select((line, index) => index % 2 == 0
                ? new AutoAdjustmentLink(line.ParticipantId, "ReturnLinked", returnIds[line.ParticipantId])
                : new AutoAdjustmentLink(line.ParticipantId, "Independent", null))
            .ToArray();
        Assert.Equal(participantCount - 1, links.Length);
        var request = new AutoAdjustmentConfirmationRequest(preview.PreviewToken, preview.Version, reason, links);
        using var first = AutoConfirmMessage("large-auto-confirm", request);
        using var response = await client.SendAsync(first);
        response.EnsureSuccessStatusCode();
        var body = await response.Content.ReadAsStringAsync();
        var receipt = await response.Content.ReadFromJsonAsync<AutoAdjustmentReceipt>();
        Assert.NotNull(receipt);
        Assert.Equal(participantCount - 1, receipt.Adjustments.Count);
        Assert.All(receipt.Adjustments, item =>
        {
            Assert.Equal(-1, item.SignedPoints);
            Assert.Equal(reason, item.Reason);
            Assert.Equal(_ownerId, item.ActorAccountId);
            var link = links.Single(candidate => candidate.ParticipantId == item.ParticipantId);
            Assert.Equal(link.Linkage, item.Linkage);
            Assert.Equal(link.ReturnEntryId, item.ReturnEntryId);
        });
        using var retry = AutoConfirmMessage("large-auto-confirm", request);
        using var replay = await client.SendAsync(retry);
        replay.EnsureSuccessStatusCode();
        Assert.Equal(body, await replay.Content.ReadAsStringAsync());
        using var changed = AutoConfirmMessage("large-auto-confirm", request with { Reason = "Different" });
        using var conflict = await client.SendAsync(changed);
        Assert.Equal(HttpStatusCode.Conflict, conflict.StatusCode);

        await using var verifyScope = _factory.Services.CreateAsyncScope();
        var verifyDb = verifyScope.ServiceProvider.GetRequiredService<PokerDbContext>();
        var command = await verifyDb.FinancialCommands.SingleAsync();
        Assert.True(command.ResultJson.Length <= 32768);
        if (participantCount == 30)
            Assert.Null(command.AutoAdjustmentResultJson);
        else
        {
            Assert.Equal("{\"AutoAdjustmentOverflow\":true}", command.ResultJson);
            Assert.True(command.AutoAdjustmentResultJson!.Length > 32768);
        }
        using var stored = JsonDocument.Parse(command.AutoAdjustmentResultJson ?? command.ResultJson);
        Assert.Equal(reason, stored.RootElement.GetProperty("SharedReason").GetString());
        var entries = await verifyDb.FinancialEntries
            .Where(item => item.EntryType == FinancialEntryType.Adjustment).ToArrayAsync();
        Assert.Equal(participantCount - 1, entries.Length);
        Assert.All(entries, item => Assert.Equal(reason, item.AdjustmentReason));
        Assert.Equal(participantCount / 2, await verifyDb.ReturnAdjustmentLinks.CountAsync());
        Assert.Equal(1, await verifyDb.AuditEvents.CountAsync());
        Assert.Equal(1, await verifyDb.RealtimeOutbox.CountAsync());
        if (participantCount > 30)
        {
            var constraintError = await Assert.ThrowsAsync<PostgresException>(() =>
                verifyDb.Database.ExecuteSqlInterpolatedAsync(
                    $"UPDATE financial_commands SET \"ResultJson\" = '{{}}' WHERE \"Id\" = {command.Id}"));
            Assert.Equal(PostgresErrorCodes.CheckViolation, constraintError.SqlState);
            var migrator = verifyDb.GetService<IMigrator>();
            await Assert.ThrowsAsync<PostgresException>(() =>
                migrator.MigrateAsync("20261230214335_Adj01ManualAdjustmentReason"));
            using var retryAfterRollback = AutoConfirmMessage("large-auto-confirm", request);
            using var replayAfterRollback = await client.SendAsync(retryAfterRollback);
            replayAfterRollback.EnsureSuccessStatusCode();
            Assert.Equal(body, await replayAfterRollback.Content.ReadAsStringAsync());
        }
    }

    [Fact]
    public async Task AutoConfirmationReplaysPreviouslyStoredFullReceipt()
    {
        var (second, _, _) = await SeedAdjustmentScenarioAsync();
        using var client = BuyInClient();
        var preview = await client.GetFromJsonAsync<AutoAdjustmentPreviewResponse>(AutoAdjustmentPath);
        Assert.NotNull(preview);
        var request = new AutoAdjustmentConfirmationRequest(preview.PreviewToken, preview.Version, "Synthetic",
        [
            new(_participantId, "Independent", null),
            new(second, "Independent", null),
        ]);
        using var first = AutoConfirmMessage("legacy-auto-replay", request);
        using var response = await client.SendAsync(first);
        response.EnsureSuccessStatusCode();
        var receipt = await response.Content.ReadFromJsonAsync<AutoAdjustmentReceipt>();
        Assert.NotNull(receipt);
        await using (var scope = _factory!.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<PokerDbContext>();
            var command = await db.FinancialCommands.SingleAsync();
            command.ResultJson = JsonSerializer.Serialize(receipt);
            await db.SaveChangesAsync();
        }
        using var retry = AutoConfirmMessage("legacy-auto-replay", request);
        using var replay = await client.SendAsync(retry);
        replay.EnsureSuccessStatusCode();
        Assert.Equal(await response.Content.ReadAsStringAsync(), await replay.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task AutoConfirmationRejectsStaleTamperedAndInvalidProvenanceWithoutEffects()
    {
        var (second, _, _) = await SeedAdjustmentScenarioAsync();
        using var client = BuyInClient();
        var preview = await client.GetFromJsonAsync<AutoAdjustmentPreviewResponse>(AutoAdjustmentPath);
        Assert.NotNull(preview);
        var request = new AutoAdjustmentConfirmationRequest(preview.PreviewToken, preview.Version, "Synthetic",
        [
            new(_participantId, "Independent", null),
            new(second, "Independent", null),
        ]);
        using var invalid = AutoConfirmMessage("bad-provenance", request with
        {
            Links = [new(_participantId, "Independent", null), new(second, "ReturnLinked", Guid.NewGuid())],
        });
        using var invalidResponse = await client.SendAsync(invalid);
        Assert.Equal(HttpStatusCode.BadRequest, invalidResponse.StatusCode);
        using var tampered = AutoConfirmMessage("tampered-preview", request with { PreviewToken = "invalid" });
        using var tamperedResponse = await client.SendAsync(tampered);
        Assert.Equal(HttpStatusCode.BadRequest, tamperedResponse.StatusCode);
        using var manual = AdjustmentMessage("change-before-confirm",
            new AdjustmentRequest(_participantId, 5, "Synthetic", "Independent", null, 1));
        using var manualResponse = await client.SendAsync(manual);
        manualResponse.EnsureSuccessStatusCode();
        using var stale = AutoConfirmMessage("stale-preview", request);
        using var staleResponse = await client.SendAsync(stale);
        await AssertStaleUncommittedAsync(staleResponse);
        await using var scope = _factory!.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PokerDbContext>();
        Assert.Equal(1, await db.FinancialCommands.CountAsync());
        Assert.Equal(1, await db.FinancialEntries.CountAsync(item => item.EntryType == FinancialEntryType.Adjustment));
        Assert.Equal(1, await db.AuditEvents.CountAsync());
        Assert.Equal(1, await db.RealtimeOutbox.CountAsync());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task LostUncommittedAdjustmentBecomesDefinitivelyStaleAfterCompetingWrite(bool automatic)
    {
        var (second, _, _) = await SeedAdjustmentScenarioAsync();
        using var owner = BuyInClient();
        var preview = await owner.GetFromJsonAsync<AutoAdjustmentPreviewResponse>(AutoAdjustmentPath);
        Assert.NotNull(preview);
        var autoRequest = new AutoAdjustmentConfirmationRequest(preview.PreviewToken, preview.Version, "Synthetic",
        [
            new(_participantId, "Independent", null),
            new(second, "Independent", null),
        ]);
        var manualRequest = new AdjustmentRequest(_participantId, 21, "Synthetic", "Independent", null, 1);
        var protection = new EphemeralDataProtectionProvider();
        await using var otherFactory = _factory!.WithWebHostBuilder(builder =>
            builder.ConfigureTestServices(services =>
                services.AddSingleton<IDataProtectionProvider>(protection)));
        using var otherReader = InvitationClient(otherFactory);
        var retryClient = automatic ? otherReader : owner;
        HttpRequestMessage Request() => automatic
            ? AutoConfirmMessage("uncommitted-retry", autoRequest)
            : AdjustmentMessage("uncommitted-retry", manualRequest);

        using var first = Request();
        first.Headers.Add("X-Test-Lose-Response", "true");
        var lostResponse = retryClient.SendAsync(first);
        try
        {
            await _control.Committed.Task.WaitAsync(Timeout);
            _control.AbortResponse.TrySetResult();
            if (automatic)
                await Assert.ThrowsAnyAsync<OperationCanceledException>(async () => await lostResponse.WaitAsync(Timeout));
            else
                await Assert.ThrowsAsync<HttpRequestException>(async () => await lostResponse.WaitAsync(Timeout));
            await using (var verify = _factory.Services.CreateAsyncScope())
            {
                var db = verify.ServiceProvider.GetRequiredService<PokerDbContext>();
                Assert.Equal(1, (await db.Games.SingleAsync(item => item.Id == _gameId)).RowVersion);
                Assert.Empty(await db.FinancialCommands.ToArrayAsync());
                Assert.Empty(await db.AuditEvents.ToArrayAsync());
                Assert.Empty(await db.RealtimeOutbox.ToArrayAsync());
            }

            using var competing = AdjustmentMessage("competing-write",
                new AdjustmentRequest(_participantId, 5, "Synthetic", "Independent", null, 1));
            using var competingResponse = await owner.SendAsync(competing);
            competingResponse.EnsureSuccessStatusCode();
            using var retry = Request();
            using var response = await retryClient.SendAsync(retry);
            await AssertStaleUncommittedAsync(response);
            using var again = Request();
            using var againResponse = await retryClient.SendAsync(again);
            await AssertStaleUncommittedAsync(againResponse);

            await using var scope = _factory.Services.CreateAsyncScope();
            var verifyDb = scope.ServiceProvider.GetRequiredService<PokerDbContext>();
            Assert.Equal(2, (await verifyDb.Games.SingleAsync(item => item.Id == _gameId)).RowVersion);
            Assert.Single(await verifyDb.FinancialCommands.ToArrayAsync());
            Assert.Single(await verifyDb.AuditEvents.ToArrayAsync());
            Assert.Single(await verifyDb.RealtimeOutbox.ToArrayAsync());
            Assert.Single(await verifyDb.FinancialEntries
                .Where(item => item.EntryType == FinancialEntryType.Adjustment).ToArrayAsync());
        }
        finally
        {
            _control.AbortResponse.TrySetResult();
        }
    }

    [Fact]
    public async Task DelayedOriginalCannotCommitAfterDefinitiveStaleRetry()
    {
        await SeedAdjustmentScenarioAsync();
        using var client = BuyInClient();
        var request = new AdjustmentRequest(_participantId, 5, "Synthetic", "Independent", null, 1);
        using var original = AdjustmentMessage("delayed-original", request);
        original.Headers.Add("X-Test-Pause-Before-Command", "true");
        var delayed = client.SendAsync(original);
        try
        {
            await _control.RequestPaused.Task.WaitAsync(Timeout);
            using var competing = AdjustmentMessage("delayed-competing", request);
            using var competingResponse = await client.SendAsync(competing);
            competingResponse.EnsureSuccessStatusCode();
            using var retry = AdjustmentMessage("delayed-original", request);
            using var retryResponse = await client.SendAsync(retry);
            await AssertStaleUncommittedAsync(retryResponse);

            _control.ResumeRequest.TrySetResult();
            using var originalResponse = await delayed.WaitAsync(Timeout);
            await AssertStaleUncommittedAsync(originalResponse);
            await using var scope = _factory!.Services.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<PokerDbContext>();
            Assert.Single(await db.FinancialCommands.ToArrayAsync());
            Assert.DoesNotContain(await db.FinancialCommands.ToArrayAsync(),
                command => command.IdempotencyKey == "delayed-original");
            Assert.Single(await db.FinancialEntries
                .Where(item => item.EntryType == FinancialEntryType.Adjustment).ToArrayAsync());
        }
        finally
        {
            _control.ResumeRequest.TrySetResult();
        }
    }

    [Fact]
    public async Task LostCommittedManualAdjustmentReplaysAfterAnotherWrite()
    {
        await SeedAdjustmentScenarioAsync();
        using var client = BuyInClient();
        var request = new AdjustmentRequest(_participantId, 5, "Synthetic", "Independent", null, 1);
        using var first = AdjustmentMessage("lost-manual", request);
        first.Headers.Add("X-Test-Lose-Response", "true");
        var lostResponse = client.SendAsync(first);
        try
        {
            await _control.Committed.Task.WaitAsync(Timeout);
            _control.AbortResponse.TrySetResult();
            await Assert.ThrowsAsync<HttpRequestException>(async () => await lostResponse.WaitAsync(Timeout));
            using var competing = AdjustmentMessage("after-lost-manual", request with { ExpectedVersion = 2 });
            using var competingResponse = await client.SendAsync(competing);
            competingResponse.EnsureSuccessStatusCode();
            using var retry = AdjustmentMessage("lost-manual", request);
            using var replay = await client.SendAsync(retry);
            replay.EnsureSuccessStatusCode();
            var receipt = await replay.Content.ReadFromJsonAsync<AdjustmentReceipt>();
            Assert.NotNull(receipt);
            Assert.Equal(2, receipt.Version);
            Assert.Equal(-5, receipt.SignedPoints);
            await using var scope = _factory!.Services.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<PokerDbContext>();
            Assert.Equal(3, (await db.Games.SingleAsync(item => item.Id == _gameId)).RowVersion);
            Assert.Equal(2, await db.FinancialCommands.CountAsync());
            Assert.Equal(2, await db.AuditEvents.CountAsync());
            Assert.Equal(2, await db.RealtimeOutbox.CountAsync());
        }
        finally
        {
            _control.AbortResponse.TrySetResult();
        }
    }

    [Fact]
    public async Task StaleOutcomeRequiresCurrentAuthorization()
    {
        var (second, _, _) = await SeedAdjustmentScenarioAsync();
        using var client = BuyInClient();
        var preview = await client.GetFromJsonAsync<AutoAdjustmentPreviewResponse>(AutoAdjustmentPath);
        Assert.NotNull(preview);
        var autoRequest = new AutoAdjustmentConfirmationRequest(preview.PreviewToken, 1, "Synthetic",
        [
            new(_participantId, "Independent", null),
            new(second, "Independent", null),
        ]);
        var request = new AdjustmentRequest(_participantId, 5, "Synthetic", "Independent", null, 1);
        using var competing = AdjustmentMessage("permission-competing", request);
        using var competingResponse = await client.SendAsync(competing);
        competingResponse.EnsureSuccessStatusCode();
        await using (var scope = _factory!.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<PokerDbContext>();
            var membership = await db.Memberships.SingleAsync(item =>
                item.GroupId == _groupId && item.AccountId == _ownerId);
            membership.RevokedAt = DateTimeOffset.UtcNow;
            await db.SaveChangesAsync();
        }
        using var manual = AdjustmentMessage("permission-manual", request);
        using var manualResponse = await client.SendAsync(manual);
        Assert.Equal(HttpStatusCode.NotFound, manualResponse.StatusCode);
        using var automatic = AutoConfirmMessage("permission-auto", autoRequest);
        using var autoResponse = await client.SendAsync(automatic);
        Assert.Equal(HttpStatusCode.NotFound, autoResponse.StatusCode);
    }

    [Fact]
    public async Task AutoConfirmationRechecksActorAndRevokedPermission()
    {
        var (second, _, _) = await SeedAdjustmentScenarioAsync();
        var organizerId = Guid.NewGuid();
        await using (var scope = _factory!.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<PokerDbContext>();
            db.UserAccounts.Add(new UserAccountEntity { Id = organizerId, Issuer = Issuer, Subject = "preview-organizer" });
            db.Memberships.Add(new MembershipEntity
            {
                Id = Guid.NewGuid(),
                GroupId = _groupId,
                AccountId = organizerId,
                Role = GroupRole.Organizer,
                OrganizerPermissions = (long)OrganizerPermission.MakeFinancialAdjustments,
            });
            await db.SaveChangesAsync();
        }
        using var organizer = BuyInClient();
        organizer.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", CreateToken("preview-organizer"));
        var preview = await organizer.GetFromJsonAsync<AutoAdjustmentPreviewResponse>(AutoAdjustmentPath);
        Assert.NotNull(preview);
        var request = new AutoAdjustmentConfirmationRequest(preview.PreviewToken, preview.Version, "Synthetic",
        [
            new(_participantId, "Independent", null),
            new(second, "Independent", null),
        ]);
        using var owner = BuyInClient();
        using var wrongActor = AutoConfirmMessage("wrong-actor", request);
        using var wrongActorResponse = await owner.SendAsync(wrongActor);
        Assert.Equal(HttpStatusCode.BadRequest, wrongActorResponse.StatusCode);
        await using (var scope = _factory!.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<PokerDbContext>();
            var membership = await db.Memberships.SingleAsync(item =>
                item.GroupId == _groupId && item.AccountId == organizerId);
            membership.OrganizerPermissions = 0;
            await db.SaveChangesAsync();
        }
        using var revoked = AutoConfirmMessage("revoked-permission", request);
        using var revokedResponse = await organizer.SendAsync(revoked);
        Assert.Equal(HttpStatusCode.Forbidden, revokedResponse.StatusCode);
        await using var verifyScope = _factory!.Services.CreateAsyncScope();
        var verifyDb = verifyScope.ServiceProvider.GetRequiredService<PokerDbContext>();
        Assert.Empty(await verifyDb.FinancialCommands.ToArrayAsync());
        Assert.Empty(await verifyDb.AuditEvents.ToArrayAsync());
        Assert.Empty(await verifyDb.RealtimeOutbox.ToArrayAsync());
    }

    [Fact]
    public async Task ConcurrentAutoConfirmationsCommitOnlyOne()
    {
        var (second, _, _) = await SeedAdjustmentScenarioAsync();
        using var client = BuyInClient();
        var preview = await client.GetFromJsonAsync<AutoAdjustmentPreviewResponse>(AutoAdjustmentPath);
        Assert.NotNull(preview);
        var request = new AutoAdjustmentConfirmationRequest(preview.PreviewToken, preview.Version, "Synthetic",
        [
            new(_participantId, "Independent", null),
            new(second, "Independent", null),
        ]);
        using var first = AutoConfirmMessage("auto-race-one", request);
        using var secondRequest = AutoConfirmMessage("auto-race-two", request);
        var responses = await Task.WhenAll(client.SendAsync(first), client.SendAsync(secondRequest));
        using (responses[0])
        using (responses[1])
        {
            Assert.Single(responses, response => response.StatusCode == HttpStatusCode.OK);
            await AssertStaleUncommittedAsync(Assert.Single(responses, response => response.StatusCode == HttpStatusCode.Conflict));
        }
        await using var scope = _factory!.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PokerDbContext>();
        Assert.Equal(1, await db.FinancialCommands.CountAsync());
        Assert.Equal(2, await db.FinancialEntries.CountAsync(item => item.EntryType == FinancialEntryType.Adjustment));
        Assert.Equal(1, await db.AuditEvents.CountAsync());
        Assert.Equal(1, await db.RealtimeOutbox.CountAsync());
    }

    [Fact]
    public async Task ReversingReturnAlsoReversesOnlyItsLinkedAutomaticAdjustment()
    {
        var (second, _, firstReturn) = await SeedAdjustmentScenarioAsync();
        using var client = BuyInClient();
        var preview = await client.GetFromJsonAsync<AutoAdjustmentPreviewResponse>(AutoAdjustmentPath);
        Assert.NotNull(preview);
        var request = new AutoAdjustmentConfirmationRequest(preview.PreviewToken, preview.Version, "Synthetic",
        [
            new(_participantId, "ReturnLinked", firstReturn),
            new(second, "Independent", null),
        ]);
        using var confirm = AutoConfirmMessage("auto-linked", request);
        using var confirmation = await client.SendAsync(confirm);
        confirmation.EnsureSuccessStatusCode();
        using var reverse = new HttpRequestMessage(HttpMethod.Post, ReversalPath)
        {
            Content = JsonContent.Create(new ReversalRequest(_participantId, firstReturn, 2, "Synthetic")),
        };
        reverse.Headers.Add("Idempotency-Key", "auto-linked-reversal");
        using var reversal = await client.SendAsync(reverse);
        reversal.EnsureSuccessStatusCode();
        var ledger = await client.GetFromJsonAsync<AdjustmentLedger>(AdjustmentPath);
        Assert.NotNull(ledger);
        Assert.True(ledger.Adjustments.Single(item => item.ParticipantId == _participantId).Reversed);
        Assert.False(ledger.Adjustments.Single(item => item.ParticipantId == second).Reversed);
    }

    [Fact]
    public async Task ManualAdjustmentPreservesResultsAndLinkedReturnReversal()
    {
        var (_, _, firstReturn) = await SeedAdjustmentScenarioAsync();
        using var client = BuyInClient();
        var input = new AdjustmentRequest(_participantId, 5, "  Synthetic recount  ",
            "ReturnLinked", firstReturn, 1);
        using var first = AdjustmentMessage("manual-linked", input);
        using var response = await client.SendAsync(first);
        response.EnsureSuccessStatusCode();
        var receipt = await response.Content.ReadFromJsonAsync<AdjustmentReceipt>();
        Assert.Equal(-5, receipt!.SignedPoints);
        Assert.Equal("Synthetic recount", receipt.Reason);
        Assert.Equal(_ownerId, receipt.ActorAccountId);
        using var replay = AdjustmentMessage("manual-linked", input);
        using var replayResponse = await client.SendAsync(replay);
        Assert.Equal(receipt, await replayResponse.Content.ReadFromJsonAsync<AdjustmentReceipt>());
        var ledger = await client.GetFromJsonAsync<AdjustmentLedger>(AdjustmentPath);
        Assert.Equal(-15, ledger!.Discrepancy);
        var total = ledger.Totals.Single(item => item.ParticipantId == _participantId);
        Assert.Equal(80, total.OriginalResult);
        Assert.Equal(-5, total.ActiveAdjustments);
        Assert.Equal(75, total.CorrectedResult);
        Assert.Equal(firstReturn, Assert.Single(ledger.Adjustments).ReturnEntryId);

        using var reverse = new HttpRequestMessage(HttpMethod.Post, ReversalPath)
        {
            Content = JsonContent.Create(new ReversalRequest(_participantId, firstReturn, 2, "Synthetic correction")),
        };
        reverse.Headers.Add("Idempotency-Key", "manual-linked-reversal");
        using var reversalResponse = await client.SendAsync(reverse);
        reversalResponse.EnsureSuccessStatusCode();
        ledger = await client.GetFromJsonAsync<AdjustmentLedger>(AdjustmentPath);
        Assert.True(Assert.Single(ledger!.Adjustments).Reversed);
        Assert.Equal(0, ledger.Totals.Single(item => item.ParticipantId == _participantId).ActiveAdjustments);
        await using var scope = _factory!.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PokerDbContext>();
        Assert.Equal(2, await db.FinancialCommands.CountAsync());
        Assert.Equal(2, await db.AuditEvents.CountAsync());
        Assert.Equal(2, await db.RealtimeOutbox.CountAsync());
        Assert.Equal(2, await db.FinancialReversals.CountAsync());
        Assert.Equal(-5, (await db.FinancialEntries.SingleAsync(item => item.Id == receipt.EntryId)).PointQuantity);
    }

    [Fact]
    public async Task RejectsInvalidAdjustmentsAndStaleOrReusedKeysWithoutEffects()
    {
        var (second, third, firstReturn) = await SeedAdjustmentScenarioAsync();
        using var client = BuyInClient();
        var input = new AdjustmentRequest(_participantId, 5, "Synthetic", "Independent", null, 1);
        AdjustmentRequest[] invalid =
        [
            input with { Points = 0 },
            input with { Points = 21 },
            input with { Reason = " " },
            input with { ParticipantId = third },
            input with { Linkage = "ReturnLinked", ReturnEntryId = Guid.NewGuid() },
            input with { ParticipantId = second, Linkage = "ReturnLinked", ReturnEntryId = firstReturn },
            input with { ReturnEntryId = firstReturn },
        ];
        for (var index = 0; index < invalid.Length; index++)
        {
            using var invalidMessage = AdjustmentMessage($"invalid-adjustment-{index}", invalid[index]);
            using var invalidResponse = await client.SendAsync(invalidMessage);
            Assert.Equal(HttpStatusCode.BadRequest, invalidResponse.StatusCode);
        }
        using var accepted = AdjustmentMessage("accepted-adjustment", input);
        using var acceptedResponse = await client.SendAsync(accepted);
        acceptedResponse.EnsureSuccessStatusCode();
        using var reused = AdjustmentMessage("accepted-adjustment", input with { Points = 6 });
        using var reusedResponse = await client.SendAsync(reused);
        Assert.Equal(HttpStatusCode.Conflict, reusedResponse.StatusCode);
        Assert.DoesNotContain("stale-uncommitted", await reusedResponse.Content.ReadAsStringAsync());
        using var stale = AdjustmentMessage("stale-adjustment", input);
        using var staleResponse = await client.SendAsync(stale);
        await AssertStaleUncommittedAsync(staleResponse);
        using var future = AdjustmentMessage("future-adjustment", input with { ExpectedVersion = 3 });
        using var futureResponse = await client.SendAsync(future);
        Assert.Equal(HttpStatusCode.Conflict, futureResponse.StatusCode);
        Assert.DoesNotContain("stale-uncommitted", await futureResponse.Content.ReadAsStringAsync());
        using var legacy = AdjustmentMessage("adj-buy-0", input);
        using var legacyResponse = await client.SendAsync(legacy);
        Assert.Equal(HttpStatusCode.Conflict, legacyResponse.StatusCode);
        Assert.DoesNotContain("stale-uncommitted", await legacyResponse.Content.ReadAsStringAsync());
        await using var scope = _factory!.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PokerDbContext>();
        Assert.Equal(1, await db.FinancialEntries.CountAsync(item => item.EntryType == FinancialEntryType.Adjustment));
        Assert.Single(await db.FinancialCommands.ToArrayAsync());
        Assert.Single(await db.AuditEvents.ToArrayAsync());
        Assert.Single(await db.RealtimeOutbox.ToArrayAsync());
    }

    [Fact]
    public async Task ManualShortageCreditReducesLossAndRetainsOriginalResult()
    {
        await SeedAdjustmentScenarioAsync(shortage: true);
        using var client = BuyInClient();
        using var message = AdjustmentMessage("manual-credit",
            new AdjustmentRequest(_participantId, 5, "Synthetic credit", "Independent", null, 1));
        using var response = await client.SendAsync(message);
        response.EnsureSuccessStatusCode();
        var receipt = await response.Content.ReadFromJsonAsync<AdjustmentReceipt>();
        Assert.Equal(5, receipt!.SignedPoints);
        var ledger = await client.GetFromJsonAsync<AdjustmentLedger>(AdjustmentPath);
        Assert.Equal(15, ledger!.Discrepancy);
        var total = ledger.Totals.Single(item => item.ParticipantId == _participantId);
        Assert.Equal(-80, total.OriginalResult);
        Assert.Equal(5, total.ActiveAdjustments);
        Assert.Equal(-75, total.CorrectedResult);
    }

    [Fact]
    public async Task ConcurrentManualAdjustmentsAtOneVersionCommitOnlyOne()
    {
        await SeedAdjustmentScenarioAsync();
        using var client = BuyInClient();
        var input = new AdjustmentRequest(_participantId, 5, "Synthetic", "Independent", null, 1);
        using var first = AdjustmentMessage("race-adjustment-a", input);
        using var second = AdjustmentMessage("race-adjustment-b", input);
        var responses = await Task.WhenAll(client.SendAsync(first), client.SendAsync(second));
        using (responses[0])
        using (responses[1])
        {
            Assert.Single(responses, response => response.StatusCode == HttpStatusCode.OK);
            await AssertStaleUncommittedAsync(Assert.Single(responses, response => response.StatusCode == HttpStatusCode.Conflict));
        }
        await using var scope = _factory!.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PokerDbContext>();
        Assert.Equal(1, await db.FinancialEntries.CountAsync(item => item.EntryType == FinancialEntryType.Adjustment));
        Assert.Single(await db.FinancialCommands.ToArrayAsync());
    }

    [Fact]
    public async Task MissingReturnsPreventManualAdjustmentWithoutEffects()
    {
        await AddExpenseParticipantAsync();
        using var client = BuyInClient();
        var ledger = await client.GetFromJsonAsync<AdjustmentLedger>(AdjustmentPath);
        Assert.Null(ledger!.Discrepancy);
        Assert.All(ledger.Totals, total =>
        {
            Assert.Null(total.OriginalResult);
            Assert.Null(total.CorrectedResult);
        });
        using var message = AdjustmentMessage("missing-returns",
            new AdjustmentRequest(_participantId, 5, "Synthetic", "Independent", null, 1));
        using var response = await client.SendAsync(message);
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        await using var scope = _factory!.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PokerDbContext>();
        Assert.Empty(await db.FinancialCommands.ToArrayAsync());
        Assert.Equal(1, await db.Games.Where(game => game.Id == _gameId).Select(game => game.RowVersion).SingleAsync());
    }

    [Fact]
    public async Task ManualAdjustmentReasonPreventsDestructiveMigrationRollback()
    {
        await SeedAdjustmentScenarioAsync();
        using var client = BuyInClient();
        using var message = AdjustmentMessage("rollback-adjustment",
            new AdjustmentRequest(_participantId, 5, "Synthetic reason", "Independent", null, 1));
        using var response = await client.SendAsync(message);
        response.EnsureSuccessStatusCode();

        await using var scope = _factory!.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PokerDbContext>();
        var migrator = db.GetService<IMigrator>();
        await Assert.ThrowsAsync<PostgresException>(() =>
            migrator.MigrateAsync("20261230002249_Auth04OwnershipTransfers"));
        Assert.Equal("Synthetic reason", await db.FinancialEntries.AsNoTracking()
            .Where(item => item.EntryType == FinancialEntryType.Adjustment)
            .Select(item => item.AdjustmentReason).SingleAsync());
    }

    [Fact]
    public async Task IndependentDeductionPreventsReturnReversalThatWouldMakeReturnsNegative()
    {
        var (_, _, firstReturn) = await SeedAdjustmentScenarioAsync();
        using var client = BuyInClient();
        using var adjustment = AdjustmentMessage("independent-adjustment",
            new AdjustmentRequest(_participantId, 5, "Synthetic", "Independent", null, 1));
        (await client.SendAsync(adjustment)).EnsureSuccessStatusCode();
        using var reverse = new HttpRequestMessage(HttpMethod.Post, ReversalPath)
        {
            Content = JsonContent.Create(new ReversalRequest(_participantId, firstReturn, 2, "Synthetic")),
        };
        reverse.Headers.Add("Idempotency-Key", "unsafe-return-reversal");
        using var response = await client.SendAsync(reverse);
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var ledger = await client.GetFromJsonAsync<AdjustmentLedger>(AdjustmentPath);
        Assert.Equal(2, ledger!.Version);
        Assert.Equal(-5, ledger.Totals.Single(item => item.ParticipantId == _participantId).ActiveAdjustments);
    }

    [Fact]
    public async Task OrganizerWithoutAdjustmentPermissionCannotWriteAndUnlinkedPlayerCannotRead()
    {
        await SeedAdjustmentScenarioAsync();
        await using (var scope = _factory!.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<PokerDbContext>();
            foreach (var (subject, role) in new[]
                { ("adjustment-organizer", GroupRole.Organizer), ("adjustment-player", GroupRole.Player) })
            {
                var account = new UserAccountEntity { Id = Guid.NewGuid(), Issuer = Issuer, Subject = subject };
                db.UserAccounts.Add(account);
                db.Memberships.Add(new MembershipEntity
                {
                    Id = Guid.NewGuid(),
                    GroupId = _groupId,
                    AccountId = account.Id,
                    Role = role,
                    OrganizerPermissions = role == GroupRole.Organizer ? (long)OrganizerPermission.CreateGames : null,
                });
            }
            await db.SaveChangesAsync();
        }
        using var client = BuyInClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", CreateToken("adjustment-organizer"));
        var ledger = await client.GetFromJsonAsync<AdjustmentLedger>(AdjustmentPath);
        Assert.False(ledger!.CanAdjust);
        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync(AutoAdjustmentPath)).StatusCode);
        using var request = AdjustmentMessage("forbidden-adjustment",
            new AdjustmentRequest(_participantId, 5, "Synthetic", "Independent", null, 1));
        using var response = await client.SendAsync(request);
        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", CreateToken("adjustment-player"));
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync(AdjustmentPath)).StatusCode);
    }

    [Fact]
    public async Task ParticipatingPlayerReadsAdjustmentHistoryButCannotWriteOrReadOtherGames()
    {
        var (_, third, firstReturn) = await SeedAdjustmentScenarioAsync();
        using (var owner = BuyInClient())
        {
            using var linked = AdjustmentMessage("player-read-linked",
                new AdjustmentRequest(_participantId, 5, "Synthetic linked", "ReturnLinked", firstReturn, 1));
            using var linkedResponse = await owner.SendAsync(linked);
            linkedResponse.EnsureSuccessStatusCode();
            var linkedReceipt = await linkedResponse.Content.ReadFromJsonAsync<AdjustmentReceipt>();
            using var independent = AdjustmentMessage("player-read-independent",
                new AdjustmentRequest(_participantId, 3, "Synthetic independent", "Independent", null, 2));
            using var independentResponse = await owner.SendAsync(independent);
            independentResponse.EnsureSuccessStatusCode();
            using var reversal = new HttpRequestMessage(HttpMethod.Post, ReversalPath)
            {
                Content = JsonContent.Create(new ReversalRequest(
                    _participantId, linkedReceipt!.EntryId, 3, "Synthetic reversal")),
            };
            reversal.Headers.Add("Idempotency-Key", "player-read-reversal");
            using var reversalResponse = await owner.SendAsync(reversal);
            reversalResponse.EnsureSuccessStatusCode();
        }

        var playerId = Guid.NewGuid();
        var otherGameId = Guid.NewGuid();
        var otherGroupId = Guid.NewGuid();
        var otherGroupGameId = Guid.NewGuid();
        await using (var scope = _factory!.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<PokerDbContext>();
            db.UserAccounts.Add(new UserAccountEntity { Id = playerId, Issuer = Issuer, Subject = "adjustment-linked-player" });
            db.Memberships.Add(new MembershipEntity
            {
                Id = Guid.NewGuid(),
                GroupId = _groupId,
                AccountId = playerId,
                Role = GroupRole.Player,
            });
            var participant = await db.GameParticipants.Include(item => item.Profile)
                .SingleAsync(item => item.Id == third);
            participant.Profile.AccountId = playerId;
            db.Groups.Add(new PokerGroupEntity
            {
                Id = otherGroupId,
                Name = "Synthetic other group",
                CreatedAt = DateTimeOffset.UtcNow,
            });
            db.Memberships.Add(new MembershipEntity
            {
                Id = Guid.NewGuid(),
                GroupId = otherGroupId,
                AccountId = _ownerId,
                Role = GroupRole.Owner,
            });
            db.Games.AddRange(
                new GameEntity
                {
                    Id = otherGameId,
                    GroupId = _groupId,
                    State = GameState.Active,
                    BuyInAmount = 10m,
                    PointsPerBuyIn = 200,
                    StartedAt = DateTimeOffset.UtcNow,
                },
                new GameEntity
                {
                    Id = otherGroupGameId,
                    GroupId = otherGroupId,
                    State = GameState.Active,
                    BuyInAmount = 10m,
                    PointsPerBuyIn = 200,
                    StartedAt = DateTimeOffset.UtcNow,
                });
            await db.SaveChangesAsync();
        }

        using var player = BuyInClient();
        player.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", CreateToken("adjustment-linked-player"));
        var ledger = await player.GetFromJsonAsync<AdjustmentLedger>(AdjustmentPath);
        Assert.NotNull(ledger);
        Assert.False(ledger.CanAdjust);
        Assert.Equal(3, ledger.Totals.Count);
        Assert.Equal(2, ledger.Adjustments.Count);
        var linkedHistory = Assert.Single(ledger.Adjustments, item => item.Reason == "Synthetic linked");
        Assert.True(linkedHistory.Reversed);
        Assert.Equal("ReturnLinked", linkedHistory.Linkage);
        Assert.Equal(firstReturn, linkedHistory.ReturnEntryId);
        Assert.Equal(_ownerId, linkedHistory.ActorAccountId);
        Assert.False(Assert.Single(ledger.Adjustments, item => item.Reason == "Synthetic independent").Reversed);
        Assert.Equal(HttpStatusCode.Forbidden, (await player.GetAsync(AutoAdjustmentPath)).StatusCode);

        using var write = AdjustmentMessage("player-denied-adjustment",
            new AdjustmentRequest(third, 1, "Synthetic", "Independent", null, 4));
        using var writeResponse = await player.SendAsync(write);
        Assert.Equal(HttpStatusCode.Forbidden, writeResponse.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await player.GetAsync(
            $"/api/v1/groups/{_groupId}/games/{otherGameId}/adjustments")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await player.GetAsync(
            $"/api/v1/groups/{otherGroupId}/games/{otherGroupGameId}/adjustments")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await player.GetAsync(
            $"/api/v1/groups/{otherGroupId}/games/{otherGroupGameId}/adjustments/auto-preview")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await player.GetAsync(
            $"/api/v1/groups/{_groupId}/games/{otherGroupGameId}/adjustments")).StatusCode);

        await using (var scope = _factory!.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<PokerDbContext>();
            var profile = await db.GameParticipants.Where(item => item.Id == third)
                .Select(item => item.Profile).SingleAsync();
            profile.AccountId = null;
            await db.SaveChangesAsync();
        }
        Assert.Equal(HttpStatusCode.NotFound, (await player.GetAsync(AdjustmentPath)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await player.GetAsync(AutoAdjustmentPath)).StatusCode);
        await using (var scope = _factory!.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<PokerDbContext>();
            var profile = await db.GameParticipants.Where(item => item.Id == third)
                .Select(item => item.Profile).SingleAsync();
            profile.AccountId = playerId;
            await db.SaveChangesAsync();
        }
        Assert.Equal(HttpStatusCode.OK, (await player.GetAsync(AdjustmentPath)).StatusCode);
        await using (var scope = _factory!.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<PokerDbContext>();
            var membership = await db.Memberships.SingleAsync(item =>
                item.GroupId == _groupId && item.AccountId == playerId);
            membership.RevokedAt = DateTimeOffset.UtcNow;
            await db.SaveChangesAsync();
        }
        Assert.Equal(HttpStatusCode.NotFound, (await player.GetAsync(AdjustmentPath)).StatusCode);
        await using var verifyScope = _factory!.Services.CreateAsyncScope();
        var verifyDb = verifyScope.ServiceProvider.GetRequiredService<PokerDbContext>();
        Assert.Equal(3, await verifyDb.FinancialCommands.CountAsync());
        Assert.Equal(3, await verifyDb.AuditEvents.CountAsync());
        Assert.Equal(3, await verifyDb.RealtimeOutbox.CountAsync());
    }
}
