using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Poker.Api.Invitations;
using Poker.Application.Authorization;
using Poker.Domain.Authorization;
using Poker.Infrastructure.Persistence;
using Poker.Infrastructure.Persistence.Entities;

namespace Poker.Api.IntegrationTests;

public sealed partial class FinancialCommandEndToEndTests
{
    private static readonly JsonSerializerOptions InvitationJsonOptions = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() },
    };

    private string InvitationsPath => $"/api/v1/groups/{_groupId}/invitations";

    private WebApplicationFactory<Program> LocalInvitationFactory() =>
        _factory!.WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
            services.AddSingleton(new LocalInvitationOptions(true))));

    private static HttpClient InvitationClient(WebApplicationFactory<Program> factory, string subject = OwnerSubject)
    {
        var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", CreateToken(subject));
        return client;
    }

    private async Task<InvitationCreated> CreateInvitationAsync(HttpClient client, string? email = null, Guid? profileId = null)
    {
        using var response = await client.PostAsJsonAsync(InvitationsPath, new CreateInvitationRequest(email, profileId));
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.NotNull(response.Headers.Location);
        Assert.Equal("no-store", response.Headers.CacheControl?.ToString());
        return (await response.Content.ReadFromJsonAsync<InvitationCreated>())!;
    }

    private static async Task<InvitationAcceptance> AcceptInvitationAsync(HttpClient client, string token, bool claim = false)
    {
        using var response = await client.PostAsJsonAsync("/api/v1/invitations/accept", new AcceptInvitationRequest(token, claim));
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<InvitationAcceptance>(InvitationJsonOptions))!;
    }

    private async Task<CapturedInvitationEmail> QueuedEmailAsync(WebApplicationFactory<Program> factory, Guid invitationId, string purpose)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PokerDbContext>();
        var protector = scope.ServiceProvider.GetRequiredService<IInvitationProtection>();
        var queued = await db.InvitationEmails.Where(x => x.InvitationId == invitationId).ToArrayAsync();
        return queued.Select(x => JsonSerializer.Deserialize<CapturedInvitationEmail>(protector.Unprotect(x.ProtectedMessage))!)
            .Single(x => x.Purpose == purpose);
    }

    [Fact]
    public async Task LocalInvitationRequiresApprovalAndNeverLinksHistoryThroughMembership()
    {
        await using var factory = LocalInvitationFactory();
        using var owner = InvitationClient(factory);
        using var applicant = InvitationClient(factory, "invitation-applicant");
        var participantId = await AddExpenseParticipantAsync();
        Guid profileId;
        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<PokerDbContext>();
            profileId = await db.GameParticipants.Where(x => x.Id == participantId).Select(x => x.ProfileId).SingleAsync();
        }
        var invitation = await CreateInvitationAsync(owner, profileId: profileId);
        var accepted = await AcceptInvitationAsync(applicant, invitation.Token!);
        Assert.Equal(InvitationRequestState.PendingApproval, accepted.State);
        Assert.Equal(HttpStatusCode.NotFound, (await applicant.GetAsync($"/api/v1/groups/{_groupId}/access")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await applicant.PostAsJsonAsync(
            "/api/v1/invitations/accept", new AcceptInvitationRequest(invitation.Token!, false))).StatusCode);
        var managed = await owner.GetFromJsonAsync<InvitationManagement>(InvitationsPath);
        Assert.Null(Assert.Single(managed!.Requests).ProfileName);
        using var decision = await owner.PostAsJsonAsync(
            InvitationsPath + $"/requests/{accepted.RequestId}/decision", new DecideInvitationRequest(true, false));
        decision.EnsureSuccessStatusCode();
        var access = await applicant.GetFromJsonAsync<GroupAccessView>($"/api/v1/groups/{_groupId}/access", InvitationJsonOptions);
        Assert.Equal(GroupRole.Player, access!.Role);
        Assert.Equal(HttpStatusCode.Forbidden, (await applicant.GetAsync(InvitationsPath)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await applicant.GetAsync(
            $"/api/v1/groups/{_groupId}/games/{_gameId}")).StatusCode);
        await using var verifyScope = factory.Services.CreateAsyncScope();
        var verifyDb = verifyScope.ServiceProvider.GetRequiredService<PokerDbContext>();
        Assert.Null((await verifyDb.Profiles.SingleAsync(x => x.Id == profileId)).AccountId);
        Assert.Equal(1, await verifyDb.AuditEvents.CountAsync(x => x.Operation == "invitation.approved"));
        Assert.Contains(await verifyDb.RealtimeOutbox.ToArrayAsync(), x => x.ResourceType == "membership");
    }

    [Fact]
    public async Task LocalEmailProofIsAccountBoundSingleUseAndNotAnEmailClaimMerge()
    {
        await using var factory = LocalInvitationFactory();
        using var owner = InvitationClient(factory);
        using var applicant = InvitationClient(factory, "email-applicant");
        using var other = InvitationClient(factory, "wrong-recipient");
        var invitation = await CreateInvitationAsync(owner, "player@example.invalid");
        Assert.Null(invitation.Token);
        var message = await QueuedEmailAsync(factory, invitation.Id, "invitation");
        var accepted = await AcceptInvitationAsync(applicant, message.Token);
        Assert.Equal(InvitationRequestState.AwaitingEmailProof, accepted.State);
        var proof = await QueuedEmailAsync(factory, invitation.Id, "email-proof");
        var verify = new VerifyInvitationRequest(accepted.RequestId, proof.Token);
        Assert.Equal(HttpStatusCode.NotFound, (await other.PostAsJsonAsync("/api/v1/invitations/verify", verify)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await applicant.GetAsync($"/api/v1/groups/{_groupId}/access")).StatusCode);
        using var verified = await applicant.PostAsJsonAsync("/api/v1/invitations/verify", verify);
        verified.EnsureSuccessStatusCode();
        Assert.Equal(InvitationRequestState.Accepted,
            (await verified.Content.ReadFromJsonAsync<InvitationAcceptance>(InvitationJsonOptions))!.State);
        Assert.Equal(HttpStatusCode.NotFound, (await applicant.PostAsJsonAsync("/api/v1/invitations/verify", verify)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await applicant.GetAsync($"/api/v1/groups/{_groupId}/access")).StatusCode);
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PokerDbContext>();
        Assert.Equal(2, await db.UserAccounts.CountAsync());
        Assert.False(await db.Profiles.AnyAsync(x => x.AccountId != null && x.AccountId != _ownerId));
        var stored = await db.Invitations.SingleAsync();
        Assert.DoesNotContain(message.Token, stored.TokenHash);
        Assert.DoesNotContain("player@example.invalid", stored.ProtectedEmail!);
        Assert.Null((await db.InvitationRequests.SingleAsync()).ProofHash);
        Assert.All(await db.InvitationEmails.ToArrayAsync(), mail =>
            Assert.DoesNotContain("player@example.invalid", mail.ProtectedMessage));
    }

    [Fact]
    public async Task LocalInvitationRejectsExpiryRevocationAndConcurrentConsumption()
    {
        await using var factory = LocalInvitationFactory();
        using var owner = InvitationClient(factory);
        using var first = InvitationClient(factory, "first-applicant");
        using var second = InvitationClient(factory, "second-applicant");
        var expired = await CreateInvitationAsync(owner);
        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<PokerDbContext>();
            var row = await db.Invitations.SingleAsync(x => x.Id == expired.Id);
            row.CreatedAt = DateTimeOffset.UtcNow.AddDays(-8);
            row.ExpiresAt = DateTimeOffset.UtcNow.AddDays(-1);
            await db.SaveChangesAsync();
        }
        var revoked = await CreateInvitationAsync(owner);
        Assert.Equal(HttpStatusCode.NoContent, (await owner.DeleteAsync(InvitationsPath + "/" + revoked.Id)).StatusCode);
        foreach (var token in new[] { expired.Token!, revoked.Token!, new string('A', 64) })
            Assert.Equal(HttpStatusCode.NotFound, (await first.PostAsJsonAsync(
                "/api/v1/invitations/accept", new AcceptInvitationRequest(token, false))).StatusCode);
        var shared = await CreateInvitationAsync(owner);
        var responses = await Task.WhenAll(
            first.PostAsJsonAsync("/api/v1/invitations/accept", new AcceptInvitationRequest(shared.Token!, false)),
            second.PostAsJsonAsync("/api/v1/invitations/accept", new AcceptInvitationRequest(shared.Token!, false)));
        Assert.Single(responses, x => x.StatusCode == HttpStatusCode.OK);
        Assert.Single(responses, x => x.StatusCode == HttpStatusCode.NotFound);
        await using var verify = factory.Services.CreateAsyncScope();
        var verifyDb = verify.ServiceProvider.GetRequiredService<PokerDbContext>();
        Assert.Equal(1, await verifyDb.InvitationRequests.CountAsync());
        Assert.Equal(1, await verifyDb.Memberships.CountAsync());
    }

    [Fact]
    public async Task LegacyProfileClaimCannotBeApprovedWithoutD148Proof()
    {
        await using var factory = LocalInvitationFactory();
        using var owner = InvitationClient(factory);
        using var first = InvitationClient(factory, "profile-first");
        using var second = InvitationClient(factory, "profile-second");
        using var manager = InvitationClient(factory, "profile-manager");
        var participant = await AddExpenseParticipantAsync();
        Guid profileId;
        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<PokerDbContext>();
            profileId = (await db.GameParticipants.SingleAsync(x => x.Id == participant)).ProfileId;
            var managerId = Guid.NewGuid();
            db.UserAccounts.Add(new UserAccountEntity { Id = managerId, Issuer = Issuer, Subject = "profile-manager" });
            db.Memberships.Add(new MembershipEntity
            {
                Id = Guid.NewGuid(),
                GroupId = _groupId,
                AccountId = managerId,
                Role = GroupRole.Organizer,
                OrganizerPermissions = (long)OrganizerPermission.ManageMembers,
            });
            await db.SaveChangesAsync();
        }
        var one = await CreateInvitationAsync(owner, profileId: profileId);
        var two = await CreateInvitationAsync(owner, profileId: profileId);
        Assert.Equal(HttpStatusCode.ServiceUnavailable, (await first.PostAsJsonAsync("/api/v1/invitations/accept",
            new AcceptInvitationRequest(one.Token!, true))).StatusCode);
        var firstRequest = await AcceptInvitationAsync(first, one.Token!);
        var secondRequest = await AcceptInvitationAsync(second, two.Token!);
        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<PokerDbContext>();
            var pending = await db.InvitationRequests.Where(x =>
                x.Id == firstRequest.RequestId || x.Id == secondRequest.RequestId).ToArrayAsync();
            foreach (var claim in pending) claim.ClaimProfile = true;
            await db.SaveChangesAsync();
        }
        var decisionPath = InvitationsPath + $"/requests/{firstRequest.RequestId}/decision";
        Assert.Equal(HttpStatusCode.ServiceUnavailable, (await owner.PostAsJsonAsync(
            decisionPath, new DecideInvitationRequest(true, false))).StatusCode);
        var claims = (await owner.GetFromJsonAsync<InvitationManagement>(InvitationsPath))!.Requests;
        var reviewed = claims.Single(x => x.Id == firstRequest.RequestId);
        Assert.Equal(profileId, reviewed.ProfileId);
        Assert.Empty((await manager.GetFromJsonAsync<InvitationManagement>(InvitationsPath))!.Requests);
        Assert.Equal(HttpStatusCode.Forbidden, (await manager.PostAsJsonAsync(decisionPath,
            new DecideInvitationRequest(false, false))).StatusCode);
        Assert.Equal(HttpStatusCode.ServiceUnavailable, (await owner.PostAsJsonAsync(decisionPath,
            new DecideInvitationRequest(true, true, reviewed.ProfileId, reviewed.ProfileVersion))).StatusCode);
        Assert.Equal(HttpStatusCode.ServiceUnavailable, (await owner.PostAsJsonAsync(
            InvitationsPath + $"/requests/{secondRequest.RequestId}/decision",
            new DecideInvitationRequest(true, true, reviewed.ProfileId, reviewed.ProfileVersion))).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await first.GetAsync($"/api/v1/groups/{_groupId}/games/{_gameId}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await second.GetAsync($"/api/v1/groups/{_groupId}/access")).StatusCode);
        await using var verify = factory.Services.CreateAsyncScope();
        var verifyDb = verify.ServiceProvider.GetRequiredService<PokerDbContext>();
        Assert.Equal(2, await verifyDb.Memberships.CountAsync());
        Assert.Equal(profileId, (await verifyDb.GameParticipants.SingleAsync(x => x.Id == participant)).ProfileId);
        Assert.Equal(0, await verifyDb.AuditEvents.CountAsync(x => x.Operation == "profile.claim.approved"));
    }

    [Fact]
    public async Task LegacyProfileClaimRemainsPendingAfterProfileChanges()
    {
        await using var factory = LocalInvitationFactory();
        using var owner = InvitationClient(factory);
        using var applicant = InvitationClient(factory, "renamed-profile-applicant");
        var participant = await AddExpenseParticipantAsync();
        Guid profileId;
        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<PokerDbContext>();
            profileId = (await db.GameParticipants.SingleAsync(x => x.Id == participant)).ProfileId;
        }
        var invitation = await CreateInvitationAsync(owner, profileId: profileId);
        var acceptance = await AcceptInvitationAsync(applicant, invitation.Token!);
        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<PokerDbContext>();
            (await db.InvitationRequests.SingleAsync(x => x.Id == acceptance.RequestId)).ClaimProfile = true;
            await db.SaveChangesAsync();
        }
        var reviewed = Assert.Single((await owner.GetFromJsonAsync<InvitationManagement>(InvitationsPath))!.Requests);
        Assert.Equal(profileId, reviewed.ProfileId);
        Assert.NotNull(reviewed.ProfileVersion);
        var path = InvitationsPath + $"/requests/{acceptance.RequestId}/decision";
        Assert.Equal(HttpStatusCode.ServiceUnavailable, (await owner.PostAsJsonAsync(path,
            new DecideInvitationRequest(true, true))).StatusCode);
        Assert.Equal(HttpStatusCode.ServiceUnavailable, (await owner.PostAsJsonAsync(path,
            new DecideInvitationRequest(true, true, Guid.NewGuid(), reviewed.ProfileVersion))).StatusCode);
        (await owner.PutAsJsonAsync($"/api/v1/groups/{_groupId}/profiles/{profileId}",
            new { displayName = "Renamed synthetic profile", expectedVersion = reviewed.ProfileVersion })).EnsureSuccessStatusCode();
        Assert.Equal(HttpStatusCode.ServiceUnavailable, (await owner.PostAsJsonAsync(path,
            new DecideInvitationRequest(true, true, reviewed.ProfileId, reviewed.ProfileVersion))).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await applicant.GetAsync($"/api/v1/groups/{_groupId}/access")).StatusCode);
        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<PokerDbContext>();
            Assert.Null((await db.Profiles.SingleAsync(x => x.Id == profileId)).AccountId);
            Assert.Equal(InvitationRequestState.PendingApproval,
                (await db.InvitationRequests.SingleAsync(x => x.Id == acceptance.RequestId)).State);
            Assert.Equal(0, await db.AuditEvents.CountAsync(x => x.Operation == "profile.claim.approved"));
        }
        var fresh = Assert.Single((await owner.GetFromJsonAsync<InvitationManagement>(InvitationsPath))!.Requests);
        Assert.Equal("Renamed synthetic profile", fresh.ProfileName);
        Assert.Equal(reviewed.ProfileVersion + 1, fresh.ProfileVersion);
        Assert.Equal(HttpStatusCode.ServiceUnavailable, (await owner.PostAsJsonAsync(path,
            new DecideInvitationRequest(true, true, fresh.ProfileId, fresh.ProfileVersion))).StatusCode);
    }

    [Fact]
    public async Task LocalInvitationPolicyRejectsStaleGroupVersion()
    {
        await using var factory = LocalInvitationFactory();
        using var owner = InvitationClient(factory);
        using var updated = await owner.PutAsJsonAsync(InvitationsPath + "/policy", new InvitationPolicyRequest(true, 1));
        updated.EnsureSuccessStatusCode();
        Assert.Equal(2, (await updated.Content.ReadFromJsonAsync<InvitationPolicyUpdated>())!.SettingsVersion);
        Assert.Equal(HttpStatusCode.Conflict,
            (await owner.PutAsJsonAsync(InvitationsPath + "/policy", new InvitationPolicyRequest(false, 1))).StatusCode);
        Assert.True((await owner.GetFromJsonAsync<InvitationManagement>(InvitationsPath))!.RequireEmailApproval);
    }

    [Fact]
    public async Task LocalApprovalPolicyRevokedAndExpiredRequestsFailClosed()
    {
        await using var factory = LocalInvitationFactory();
        using var owner = InvitationClient(factory);
        using var applicant = InvitationClient(factory, "pending-email");
        (await owner.PutAsJsonAsync(InvitationsPath + "/policy", new InvitationPolicyRequest(true, 1))).EnsureSuccessStatusCode();
        var invitation = await CreateInvitationAsync(owner, "pending@example.invalid");
        var email = await QueuedEmailAsync(factory, invitation.Id, "invitation");
        var accepted = await AcceptInvitationAsync(applicant, email.Token);
        var proof = await QueuedEmailAsync(factory, invitation.Id, "email-proof");
        var verified = await applicant.PostAsJsonAsync("/api/v1/invitations/verify",
            new VerifyInvitationRequest(accepted.RequestId, proof.Token));
        Assert.Equal(InvitationRequestState.PendingApproval,
            (await verified.Content.ReadFromJsonAsync<InvitationAcceptance>(InvitationJsonOptions))!.State);
        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<PokerDbContext>();
            (await db.InvitationRequests.SingleAsync()).ExpiresAt = DateTimeOffset.UtcNow.AddMinutes(-1);
            await db.SaveChangesAsync();
        }
        Assert.Equal(HttpStatusCode.Conflict, (await owner.PostAsJsonAsync(
            InvitationsPath + $"/requests/{accepted.RequestId}/decision", new DecideInvitationRequest(true, false))).StatusCode);
        Assert.Empty((await owner.GetFromJsonAsync<InvitationManagement>(InvitationsPath))!.Requests);
        Assert.Equal(HttpStatusCode.NotFound, (await applicant.GetAsync($"/api/v1/groups/{_groupId}/access")).StatusCode);
    }

    [Fact]
    public async Task LocalInvitationDoesNotQueueRealAddressesOrCrossGroupProfilesAndCanBeDisabled()
    {
        await using var factory = LocalInvitationFactory();
        using var owner = InvitationClient(factory);
        Assert.Equal(HttpStatusCode.BadRequest, (await owner.PostAsJsonAsync(
            InvitationsPath, new CreateInvitationRequest("synthetic@example.com", null))).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await owner.PostAsJsonAsync(
            InvitationsPath, new CreateInvitationRequest(null, Guid.NewGuid()))).StatusCode);
        using var disabled = InvitationClient(_factory!);
        Assert.Equal(HttpStatusCode.ServiceUnavailable, (await disabled.GetAsync(InvitationsPath)).StatusCode);
        await using var production = _factory!.WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment("Production");
            builder.ConfigureAppConfiguration((_, config) => config.AddInMemoryCollection(
                new Dictionary<string, string?> { ["Invitations:EnableLocalCapture"] = "true" }));
        });
        using var productionClient = InvitationClient(production);
        Assert.Equal(HttpStatusCode.ServiceUnavailable, (await productionClient.GetAsync(InvitationsPath)).StatusCode);
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PokerDbContext>();
        Assert.Empty(await db.Invitations.ToArrayAsync());
        Assert.Empty(await db.InvitationEmails.ToArrayAsync());
    }

    [Fact]
    public async Task LocalMailboxRetriesFailureWithoutClaimingDelivery()
    {
        await using var factory = LocalInvitationFactory();
        using var owner = InvitationClient(factory);
        var invitation = await CreateInvitationAsync(owner, "delivery@example.invalid");
        var worker = new LocalInvitationMailbox(
            factory.Services.GetRequiredService<IServiceScopeFactory>(),
            new UnavailableInvitationProtection(),
            TimeProvider.System,
            NullLogger<LocalInvitationMailbox>.Instance);
        Assert.Equal(1, await worker.CaptureBatchAsync(CancellationToken.None));
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PokerDbContext>();
        var queued = await db.InvitationEmails.SingleAsync(x => x.InvitationId == invitation.Id);
        Assert.Null(queued.CapturedAt);
        Assert.Equal(1, queued.Attempts);
        Assert.True(queued.NextAttemptAt > DateTimeOffset.UtcNow);
        Assert.NotEmpty(queued.ProtectedMessage);
        Assert.Empty(await db.InvitationRequests.ToArrayAsync());
        queued.NextAttemptAt = DateTimeOffset.UtcNow.AddSeconds(-1);
        await db.SaveChangesAsync();
        var path = Path.Combine(LocalInvitationMailbox.DirectoryPath, $"{queued.Id:N}.json");
        try
        {
            var successfulWorker = new LocalInvitationMailbox(
                factory.Services.GetRequiredService<IServiceScopeFactory>(),
                factory.Services.GetRequiredService<IInvitationProtection>(),
                TimeProvider.System,
                NullLogger<LocalInvitationMailbox>.Instance);
            Assert.Equal(1, await successfulWorker.CaptureBatchAsync(CancellationToken.None));
            Assert.Equal(0, await successfulWorker.CaptureBatchAsync(CancellationToken.None));
            var captured = JsonSerializer.Deserialize<CapturedInvitationEmail>(await File.ReadAllTextAsync(path));
            Assert.Equal("delivery@example.invalid", captured!.Recipient);
            Assert.Equal("invitation", captured.Purpose);
            await db.Entry(queued).ReloadAsync();
            Assert.NotNull(queued.CapturedAt);
            Assert.Empty(queued.ProtectedMessage);
        }
        finally
        {
            if (File.Exists(path)) File.Delete(path);
        }
    }

    [Fact]
    public async Task LocalInvitationLimitsCreationAndActorRequestsWithoutLeakingEnumeration()
    {
        await using var factory = LocalInvitationFactory();
        using var owner = InvitationClient(factory);
        using var applicant = InvitationClient(factory, "rate-limited");
        var invitation = await CreateInvitationAsync(owner);
        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var store = scope.ServiceProvider.GetRequiredService<IInvitations>();
            for (var index = 1; index < 20; index++)
                Assert.Equal(InvitationStatus.Succeeded, (await store.CreateAsync(
                    new ActorIdentity(Issuer, OwnerSubject), _groupId, new(null, null), "synthetic", CancellationToken.None)).Status);
            Assert.Equal(InvitationStatus.Conflict, (await store.CreateAsync(
                new ActorIdentity(Issuer, OwnerSubject), _groupId, new(null, null), "synthetic", CancellationToken.None)).Status);
        }
        for (var index = 0; index < 20; index++)
        {
            using var invalid = await applicant.PostAsJsonAsync("/api/v1/invitations/accept",
                new AcceptInvitationRequest(new string('F', 64), false));
            Assert.Equal(HttpStatusCode.NotFound, invalid.StatusCode);
            Assert.DoesNotContain(invitation.Id.ToString(), await invalid.Content.ReadAsStringAsync());
        }
        Assert.Equal(HttpStatusCode.TooManyRequests, (await applicant.PostAsJsonAsync(
            "/api/v1/invitations/accept", new AcceptInvitationRequest(invitation.Token!, false))).StatusCode);
    }

    [Fact]
    public async Task LocalInvitationBoundsMailboxChallengesPerInvitation()
    {
        await using var factory = LocalInvitationFactory();
        using var owner = InvitationClient(factory);
        var invitation = await CreateInvitationAsync(owner, "bounded@example.invalid");
        var mail = await QueuedEmailAsync(factory, invitation.Id, "invitation");
        for (var index = 0; index < 21; index++)
        {
            using var applicant = InvitationClient(factory, $"bounded-applicant-{index}");
            using var accepted = await applicant.PostAsJsonAsync(
                "/api/v1/invitations/accept", new AcceptInvitationRequest(mail.Token, false));
            Assert.Equal(index < 20 ? HttpStatusCode.OK : HttpStatusCode.Conflict, accepted.StatusCode);
        }
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PokerDbContext>();
        Assert.Equal(20, await db.InvitationRequests.CountAsync());
        Assert.Equal(21, await db.InvitationEmails.CountAsync());
        Assert.Equal(1, await db.Memberships.CountAsync());
    }

    [Fact]
    public async Task LocalInvitationRejectsExpiredProofRevokedPendingAndReplayedRejection()
    {
        await using var factory = LocalInvitationFactory();
        using var owner = InvitationClient(factory);
        using var applicant = InvitationClient(factory, "expired-proof");
        var invitation = await CreateInvitationAsync(owner, "expiry@example.invalid");
        var email = await QueuedEmailAsync(factory, invitation.Id, "invitation");
        var accepted = await AcceptInvitationAsync(applicant, email.Token);
        var proof = await QueuedEmailAsync(factory, invitation.Id, "email-proof");
        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<PokerDbContext>();
            (await db.InvitationRequests.SingleAsync()).ProofExpiresAt = DateTimeOffset.UtcNow.AddSeconds(-1);
            await db.SaveChangesAsync();
        }
        Assert.Equal(HttpStatusCode.NotFound, (await applicant.PostAsJsonAsync("/api/v1/invitations/verify",
            new VerifyInvitationRequest(accepted.RequestId, proof.Token))).StatusCode);
        var shared = await CreateInvitationAsync(owner);
        var pending = await AcceptInvitationAsync(applicant, shared.Token!);
        (await owner.DeleteAsync(InvitationsPath + "/" + shared.Id)).EnsureSuccessStatusCode();
        Assert.Equal(HttpStatusCode.Conflict, (await owner.PostAsJsonAsync(
            InvitationsPath + $"/requests/{pending.RequestId}/decision", new DecideInvitationRequest(true, false))).StatusCode);
        var another = await CreateInvitationAsync(owner);
        var rejected = await AcceptInvitationAsync(applicant, another.Token!);
        var path = InvitationsPath + $"/requests/{rejected.RequestId}/decision";
        (await owner.PostAsJsonAsync(path, new DecideInvitationRequest(false, false))).EnsureSuccessStatusCode();
        Assert.Equal(HttpStatusCode.Conflict, (await owner.PostAsJsonAsync(path, new DecideInvitationRequest(true, false))).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await applicant.GetAsync($"/api/v1/groups/{_groupId}/access")).StatusCode);
    }

    [Fact]
    public async Task LocalExpiredEmailProofCanRecoverByRevocationAndReplacement()
    {
        await using var factory = LocalInvitationFactory();
        using var owner = InvitationClient(factory);
        using var applicant = InvitationClient(factory, "replacement-applicant");
        var original = await CreateInvitationAsync(owner, "replacement@example.invalid");
        var originalEmail = await QueuedEmailAsync(factory, original.Id, "invitation");
        var originalRequest = await AcceptInvitationAsync(applicant, originalEmail.Token);
        var oldProof = await QueuedEmailAsync(factory, original.Id, "email-proof");
        var delayedWorker = new LocalInvitationMailbox(
            factory.Services.GetRequiredService<IServiceScopeFactory>(),
            new UnavailableInvitationProtection(),
            TimeProvider.System,
            NullLogger<LocalInvitationMailbox>.Instance);
        Assert.Equal(2, await delayedWorker.CaptureBatchAsync(CancellationToken.None));
        string[] capturePaths;
        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<PokerDbContext>();
            (await db.InvitationRequests.SingleAsync()).ProofExpiresAt = DateTimeOffset.UtcNow.AddSeconds(-1);
            var delayed = await db.InvitationEmails.Where(x => x.InvitationId == original.Id).ToArrayAsync();
            Assert.All(delayed, item => { Assert.Null(item.CapturedAt); Assert.Equal(1, item.Attempts); });
            capturePaths = delayed.Select(item => Path.Combine(LocalInvitationMailbox.DirectoryPath, $"{item.Id:N}.json")).ToArray();
            foreach (var item in delayed) item.NextAttemptAt = DateTimeOffset.UtcNow.AddSeconds(-1);
            await db.SaveChangesAsync();
        }
        try
        {
            var captureWorker = new LocalInvitationMailbox(
                factory.Services.GetRequiredService<IServiceScopeFactory>(),
                factory.Services.GetRequiredService<IInvitationProtection>(),
                TimeProvider.System,
                NullLogger<LocalInvitationMailbox>.Instance);
            Assert.Equal(2, await captureWorker.CaptureBatchAsync(CancellationToken.None));
            var messages = new List<CapturedInvitationEmail>();
            foreach (var capturePath in capturePaths)
                messages.Add(JsonSerializer.Deserialize<CapturedInvitationEmail>(await File.ReadAllTextAsync(capturePath))!);
            Assert.Equal(oldProof.Token, messages.Single(message => message.Purpose == "email-proof").Token);
        }
        finally
        {
            foreach (var capturePath in capturePaths)
                if (File.Exists(capturePath)) File.Delete(capturePath);
        }
        var oldVerification = new VerifyInvitationRequest(originalRequest.RequestId, oldProof.Token);
        Assert.Equal(HttpStatusCode.NotFound, (await applicant.PostAsJsonAsync("/api/v1/invitations/verify", oldVerification)).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await applicant.PostAsJsonAsync("/api/v1/invitations/accept",
            new AcceptInvitationRequest(originalEmail.Token, false))).StatusCode);
        (await owner.DeleteAsync(InvitationsPath + "/" + original.Id)).EnsureSuccessStatusCode();
        Assert.Equal(HttpStatusCode.NotFound, (await applicant.PostAsJsonAsync("/api/v1/invitations/accept",
            new AcceptInvitationRequest(originalEmail.Token, false))).StatusCode);
        var replacement = await CreateInvitationAsync(owner, "replacement@example.invalid");
        var newEmail = await QueuedEmailAsync(factory, replacement.Id, "invitation");
        var newRequest = await AcceptInvitationAsync(applicant, newEmail.Token);
        var newProof = await QueuedEmailAsync(factory, replacement.Id, "email-proof");
        var newVerification = new VerifyInvitationRequest(newRequest.RequestId, newProof.Token);
        (await applicant.PostAsJsonAsync("/api/v1/invitations/verify", newVerification)).EnsureSuccessStatusCode();
        Assert.Equal(HttpStatusCode.NotFound, (await applicant.PostAsJsonAsync("/api/v1/invitations/verify", oldVerification)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await applicant.PostAsJsonAsync("/api/v1/invitations/verify", newVerification)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await applicant.GetAsync($"/api/v1/groups/{_groupId}/access")).StatusCode);
    }

    [Fact]
    public async Task LocalInvitationRechecksManagerDelegationAndRestoresRevokedMembersOnlyAsPlayers()
    {
        await using var factory = LocalInvitationFactory();
        using var owner = InvitationClient(factory);
        using var applicant = InvitationClient(factory, "revoked-organizer");
        using var manager = InvitationClient(factory, "delegated-manager");
        var applicantId = Guid.NewGuid();
        var managerId = Guid.NewGuid();
        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<PokerDbContext>();
            db.UserAccounts.AddRange(
                new UserAccountEntity { Id = applicantId, Issuer = Issuer, Subject = "revoked-organizer" },
                new UserAccountEntity { Id = managerId, Issuer = Issuer, Subject = "delegated-manager" });
            db.Memberships.AddRange(
                new MembershipEntity
                {
                    Id = Guid.NewGuid(),
                    GroupId = _groupId,
                    AccountId = applicantId,
                    Role = GroupRole.Organizer,
                    OrganizerPermissions = (long)OrganizerPermission.ManageMembers,
                    RevokedAt = DateTimeOffset.UtcNow,
                },
                new MembershipEntity
                {
                    Id = Guid.NewGuid(),
                    GroupId = _groupId,
                    AccountId = managerId,
                    Role = GroupRole.Organizer,
                    OrganizerPermissions = (long)OrganizerPermission.ManageMembers,
                });
            await db.SaveChangesAsync();
        }
        Assert.Equal(HttpStatusCode.Forbidden, (await manager.PutAsJsonAsync(
            InvitationsPath + "/policy", new InvitationPolicyRequest(true, 1))).StatusCode);
        var invitation = await CreateInvitationAsync(manager);
        var pending = await AcceptInvitationAsync(applicant, invitation.Token!);
        var decisionPath = InvitationsPath + $"/requests/{pending.RequestId}/decision";
        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<PokerDbContext>();
            var member = await db.Memberships.SingleAsync(x => x.AccountId == managerId);
            member.OrganizerPermissions = 0;
            await db.SaveChangesAsync();
        }
        Assert.Equal(HttpStatusCode.Forbidden, (await manager.PostAsJsonAsync(
            decisionPath, new DecideInvitationRequest(true, false))).StatusCode);
        (await owner.PostAsJsonAsync(decisionPath, new DecideInvitationRequest(true, false))).EnsureSuccessStatusCode();
        var access = await applicant.GetFromJsonAsync<GroupAccessView>(
            $"/api/v1/groups/{_groupId}/access", InvitationJsonOptions);
        Assert.Equal(GroupRole.Player, access!.Role);
        await using var verification = factory.Services.CreateAsyncScope();
        var restored = await verification.ServiceProvider.GetRequiredService<PokerDbContext>()
            .Memberships.SingleAsync(x => x.AccountId == applicantId);
        Assert.Null(restored.RevokedAt);
        Assert.Null(restored.OrganizerPermissions);
    }

    private sealed class UnavailableInvitationProtection : IInvitationProtection
    {
        public string Protect(string value) => throw new CryptographicException("Synthetic unavailable key.");
        public string Unprotect(string value) => throw new CryptographicException("Synthetic unavailable key.");
    }
}
