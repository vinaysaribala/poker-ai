using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Poker.Application.Authorization;
using Poker.Domain.Authorization;
using Poker.Infrastructure.Persistence;
using Poker.Infrastructure.Persistence.Entities;

namespace Poker.Api.IntegrationTests;

public sealed partial class FinancialCommandEndToEndTests
{
    private string ClaimsPath => $"/api/v1/groups/{_groupId}/claims";
    private const string ClaimEmail = "claimant@example.invalid";
    private const string ClaimMobile = "+12025550123";

    private async Task<Guid> ContactProfileAsync(HttpClient owner, string? email, string? mobile, int order = 2)
    {
        var id = await AddExpenseParticipantAsync(order);
        await using var scope = _factory!.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PokerDbContext>();
        var profileId = await db.GameParticipants.Where(x => x.Id == id).Select(x => x.ProfileId).SingleAsync();
        (await owner.PutAsJsonAsync($"{ClaimsPath}/contacts/{profileId}", new SaveClaimContact(email, mobile, 1)))
            .EnsureSuccessStatusCode();
        var stored = (await db.Profiles.SingleAsync(x => x.Id == profileId)).ProtectedClaimContact;
        Assert.DoesNotContain(email ?? mobile!, stored);
        return profileId;
    }

    private async Task<string> RotateAsync(HttpClient owner)
    {
        var response = await owner.PostAsync($"{ClaimsPath}/code", null);
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<ClaimCode>())!.Code;
    }

    private static async Task<VerifyClaim> ChallengeAsync(WebApplicationFactory<Program> factory,
        HttpClient client, string code, string contact)
    {
        var response = await client.PostAsJsonAsync("/api/v1/claims/start", new StartClaim(code, contact));
        response.EnsureSuccessStatusCode();
        var receipt = await response.Content.ReadFromJsonAsync<ClaimReceipt>();
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PokerDbContext>();
        var row = await db.ProfileClaims.SingleAsync(x => x.Id == receipt!.RequestId);
        Assert.DoesNotContain(contact, row.ProtectedPayload);
        var message = JsonSerializer.Deserialize<CapturedInvitationEmail>(
            scope.ServiceProvider.GetRequiredService<IInvitationProtection>().Unprotect(row.ProtectedMessage!))!;
        Assert.Equal(contact, message.Recipient);
        return new(row.Id, message.Token);
    }

    private static async Task<bool> ProveAsync(HttpClient client, VerifyClaim proof)
    {
        var response = await client.PostAsJsonAsync("/api/v1/claims/verify", proof);
        response.EnsureSuccessStatusCode();
        return await response.Content.ReadFromJsonAsync<bool>();
    }

    private async Task<IReadOnlyList<PendingClaim>> PendingAsync(HttpClient owner) =>
        (await owner.GetFromJsonAsync<ClaimManagement>(ClaimsPath))!.Requests;

    private Task<HttpResponseMessage> DecideAsync(HttpClient owner, PendingClaim row, Guid profile, bool approve = true) =>
        owner.PostAsJsonAsync($"{ClaimsPath}/requests/{row.RequestId}/decision",
            new ClaimDecision(approve, profile, 2, true));

    [Theory]
    [InlineData(ClaimEmail, null)]
    [InlineData(null, ClaimMobile)]
    public async Task ProfileClaimRequiresMatchingProofAndOwnerAndPreservesGame(string? email, string? mobile)
    {
        await using var factory = LocalInvitationFactory();
        using var owner = InvitationClient(factory);
        using var claimant = InvitationClient(factory, "profile-applicant");
        using var other = InvitationClient(factory, "other-applicant");
        var profile = await ContactProfileAsync(owner, email, mobile);
        var code = await RotateAsync(owner);
        var proof = await ChallengeAsync(factory, claimant, code, email ?? mobile!);
        Assert.Empty(await PendingAsync(owner));
        Assert.False(await ProveAsync(other, proof));
        Assert.True(await ProveAsync(claimant, proof));
        Assert.False(await ProveAsync(claimant, proof));
        var pending = Assert.Single(await PendingAsync(owner));
        var game = $"/api/v1/groups/{_groupId}/games/{_gameId}";
        Assert.Equal(HttpStatusCode.NotFound, (await claimant.GetAsync(game)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await DecideAsync(claimant, pending, profile)).StatusCode);
        var race = await Task.WhenAll(DecideAsync(owner, pending, profile), DecideAsync(owner, pending, profile));
        Assert.Single(race, r => r.IsSuccessStatusCode);
        Assert.Single(race, r => r.StatusCode == HttpStatusCode.Conflict);
        Assert.Equal(HttpStatusCode.OK, (await claimant.GetAsync(game)).StatusCode);
        foreach (var path in new[] { BuyInPath, ReturnPath, ExpensePath, ReversalPath })
        {
            Assert.Equal(HttpStatusCode.OK, (await claimant.GetAsync(path)).StatusCode);
            Assert.Equal(HttpStatusCode.NotFound, (await other.GetAsync(path)).StatusCode);
        }
        Assert.Equal(HttpStatusCode.NotFound, (await other.GetAsync(game)).StatusCode);
        Assert.Empty(await PendingAsync(owner));
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PokerDbContext>();
        Assert.Equal(pending.AccountId, (await db.Profiles.SingleAsync(x => x.Id == profile)).AccountId);
        Assert.True(await db.GameParticipants.AnyAsync(x => x.GameId == _gameId && x.ProfileId == profile));
        Assert.Equal(1, await db.AuditEvents.CountAsync(x => x.Operation == "profile.claim.approved"));
    }

    [Fact]
    public async Task ProfileClaimCompetingAccountsCannotReplaceAnExistingLink()
    {
        await using var factory = LocalInvitationFactory();
        using var owner = InvitationClient(factory);
        using var first = InvitationClient(factory, "first-claimant");
        using var second = InvitationClient(factory, "second-claimant");
        var profile = await ContactProfileAsync(owner, ClaimEmail, ClaimMobile);
        var code = await RotateAsync(owner);
        Assert.True(await ProveAsync(first, await ChallengeAsync(factory, first, code, ClaimEmail)));
        Assert.True(await ProveAsync(second, await ChallengeAsync(factory, second, code, ClaimMobile)));
        var rows = await PendingAsync(owner);
        Assert.Equal(2, rows.Count);
        var race = await Task.WhenAll(rows.Select(row => DecideAsync(owner, row, profile)));
        Assert.Single(race, response => response.IsSuccessStatusCode);
        Assert.Single(race, response => response.StatusCode == HttpStatusCode.Conflict);
        var reads = await Task.WhenAll(first.GetAsync(BuyInPath), second.GetAsync(BuyInPath));
        Assert.Single(reads, response => response.IsSuccessStatusCode);
        Assert.Single(reads, response => response.StatusCode == HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task ProfileClaimRejectsExpiredProofAndRotationInvalidatesPendingDecision()
    {
        await using var factory = LocalInvitationFactory();
        using var owner = InvitationClient(factory);
        using var client = InvitationClient(factory, "profile-applicant");
        var profile = await ContactProfileAsync(owner, ClaimEmail, null);
        var code = await RotateAsync(owner);
        var proof = await ChallengeAsync(factory, client, code, ClaimEmail);
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PokerDbContext>();
        await db.ProfileClaims.Where(x => x.Id == proof.RequestId)
            .ExecuteUpdateAsync(update => update.SetProperty(x => x.ExpiresAt, DateTimeOffset.UtcNow.AddMinutes(-1)));
        Assert.False(await ProveAsync(client, proof));
        Assert.True(await ProveAsync(client, await ChallengeAsync(factory, client, code, ClaimEmail)));
        var pending = Assert.Single(await PendingAsync(owner));
        await RotateAsync(owner);
        Assert.Equal(HttpStatusCode.Conflict, (await DecideAsync(owner, pending, profile)).StatusCode);
        Assert.Empty(await PendingAsync(owner));
        Assert.Null((await db.Profiles.SingleAsync(p => p.Id == profile)).AccountId);
    }

    [Fact]
    public async Task ProfileClaimCombinesVerifiedContactsAndRejectsStaleSelection()
    {
        await using var factory = LocalInvitationFactory();
        using var owner = InvitationClient(factory);
        using var claimant = InvitationClient(factory, "profile-applicant");
        var first = await ContactProfileAsync(owner, ClaimEmail, ClaimMobile);
        var second = await ContactProfileAsync(owner, null, ClaimMobile, 3);
        var code = await RotateAsync(owner);
        Assert.True(await ProveAsync(claimant, await ChallengeAsync(factory, claimant, code, ClaimEmail)));
        var original = Assert.Single(await PendingAsync(owner));
        Assert.True(await ProveAsync(claimant, await ChallengeAsync(factory, claimant, code, ClaimMobile)));
        var combined = Assert.Single(await PendingAsync(owner));
        Assert.Equal(2, combined.Candidates.Count);
        Assert.Equal(HttpStatusCode.Conflict, (await DecideAsync(owner, original, first)).StatusCode);
        (await owner.PutAsJsonAsync($"{ClaimsPath}/contacts/{first}", new SaveClaimContact(null, null, 2)))
            .EnsureSuccessStatusCode();
        Assert.Equal(HttpStatusCode.Conflict, (await DecideAsync(owner, combined, second)).StatusCode);
        Assert.True(await ProveAsync(claimant, await ChallengeAsync(factory, claimant, code, ClaimMobile)));
        var fresh = Assert.Single(await PendingAsync(owner));
        Assert.Equal(second, Assert.Single(fresh.Candidates).ProfileId);
        (await DecideAsync(owner, fresh, second, false)).EnsureSuccessStatusCode();
        Assert.Equal(HttpStatusCode.Conflict, (await DecideAsync(owner, fresh, second)).StatusCode);
    }

    [Fact]
    public async Task ProfileClaimSameContactInTwoGroupsRequiresSeparateDecisions()
    {
        await using var factory = LocalInvitationFactory();
        using var owner = InvitationClient(factory);
        using var client = InvitationClient(factory, "profile-applicant");
        var other = Guid.NewGuid();
        var profile = Guid.NewGuid();
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PokerDbContext>();
        db.AddRange(
            new PokerGroupEntity { Id = other, Name = "Other synthetic group", CreatedAt = DateTimeOffset.UtcNow },
            new MembershipEntity { Id = Guid.NewGuid(), GroupId = other, AccountId = _ownerId, Role = GroupRole.Owner },
            new ProfileEntity { Id = profile, GroupId = other, DisplayName = "Another participant" });
        await db.SaveChangesAsync();
        var otherPath = $"/api/v1/groups/{other}/claims";
        (await owner.PutAsJsonAsync($"{otherPath}/contacts/{profile}", new SaveClaimContact(ClaimEmail, null, 1)))
            .EnsureSuccessStatusCode();
        var otherCode = (await (await owner.PostAsync($"{otherPath}/code", null)).Content.ReadFromJsonAsync<ClaimCode>())!;
        var first = await ContactProfileAsync(owner, ClaimEmail, null);
        var code = await RotateAsync(owner);
        Assert.True(await ProveAsync(client, await ChallengeAsync(factory, client, code, ClaimEmail)));
        Assert.True(await ProveAsync(client, await ChallengeAsync(factory, client, code, ClaimEmail)));
        var row = Assert.Single(await PendingAsync(owner));
        Assert.Empty((await owner.GetFromJsonAsync<ClaimManagement>(otherPath))!.Requests);
        (await DecideAsync(owner, row, first)).EnsureSuccessStatusCode();
        Assert.True(await ProveAsync(client, await ChallengeAsync(factory, client, otherCode.Code, ClaimEmail)));
        var second = Assert.Single((await owner.GetFromJsonAsync<ClaimManagement>(otherPath))!.Requests);
        Assert.Equal(HttpStatusCode.Conflict, (await DecideAsync(owner, second, first)).StatusCode);
        (await owner.PostAsJsonAsync($"{otherPath}/requests/{second.RequestId}/decision",
            new ClaimDecision(false, null, null, false))).EnsureSuccessStatusCode();
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync($"/api/v1/groups/{other}/access")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync($"/api/v1/groups/{_groupId}/access")).StatusCode);
    }

    [Fact]
    public async Task ProfileClaimUnknownContactsAndInvalidCodesDoNotRevealMatches()
    {
        await using var factory = LocalInvitationFactory();
        using var owner = InvitationClient(factory);
        using var claimant = InvitationClient(factory, "profile-applicant");
        await ContactProfileAsync(owner, ClaimEmail, null);
        var code = await RotateAsync(owner);
        Assert.True(await ProveAsync(claimant, await ChallengeAsync(factory, claimant, code, ClaimMobile)));
        Assert.True(await ProveAsync(claimant, await ChallengeAsync(factory, claimant, "unknown", ClaimEmail)));
        var proof = await ChallengeAsync(factory, claimant, code, ClaimEmail);
        for (var i = 0; i < 5; i++)
            Assert.False(await ProveAsync(claimant, proof with { Token = "wrong" }));
        Assert.False(await ProveAsync(claimant, proof));
        Assert.Empty(await PendingAsync(owner));
    }

    [Fact]
    public async Task ProfileClaimChallengeLimitDoesNotRevealMatchesOrSupersededDecisions()
    {
        await using var factory = LocalInvitationFactory();
        using var owner = InvitationClient(factory);
        using var matched = InvitationClient(factory, "matched-rate-applicant");
        using var unmatched = InvitationClient(factory, "unmatched-rate-applicant");
        await ContactProfileAsync(owner, ClaimEmail, ClaimMobile);
        var code = await RotateAsync(owner);
        Guid? firstMatchedChallenge = null;
        Guid? originalDecision = null;

        for (var index = 0; index < 6; index++)
        {
            var matchedContact = index == 1 ? ClaimMobile : ClaimEmail;
            var unmatchedContact = index == 1 ? "+12025550180" : "unmatched@example.invalid";
            var unmatchedCode = index % 2 == 0 ? code : "unknown";
            var matchedProof = await ChallengeAsync(factory, matched, code, matchedContact);
            var unmatchedProof = await ChallengeAsync(factory, unmatched, unmatchedCode, unmatchedContact);
            firstMatchedChallenge ??= matchedProof.RequestId;
            Assert.True(await ProveAsync(matched, matchedProof));
            Assert.True(await ProveAsync(unmatched, unmatchedProof));
            if (index == 0) originalDecision = Assert.Single(await PendingAsync(owner)).RequestId;
            if (index == 1)
                Assert.NotEqual(originalDecision, Assert.Single(await PendingAsync(owner)).RequestId);
        }

        using var matchedLimit = await matched.PostAsJsonAsync(
            "/api/v1/claims/start", new StartClaim(code, ClaimEmail));
        using var unmatchedLimit = await unmatched.PostAsJsonAsync(
            "/api/v1/claims/start", new StartClaim(code, "unmatched@example.invalid"));
        Assert.Equal(HttpStatusCode.Conflict, matchedLimit.StatusCode);
        Assert.Equal(matchedLimit.StatusCode, unmatchedLimit.StatusCode);

        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PokerDbContext>();
        await db.ProfileClaims.Where(row => row.Id == firstMatchedChallenge)
            .ExecuteUpdateAsync(update => update.SetProperty(row => row.CreatedAt, DateTimeOffset.UtcNow.AddMinutes(-11)));
        using var afterWindow = await matched.PostAsJsonAsync(
            "/api/v1/claims/start", new StartClaim(code, ClaimEmail));
        Assert.Equal(HttpStatusCode.OK, afterWindow.StatusCode);
    }

    [Fact]
    public async Task ProfileClaimChallengeLimitSerializesConcurrentStarts()
    {
        await using var factory = LocalInvitationFactory();
        using var claimant = InvitationClient(factory, "concurrent-rate-applicant");
        var responses = await Task.WhenAll(Enumerable.Range(0, 7).Select(_ =>
            claimant.PostAsJsonAsync("/api/v1/claims/start",
                new StartClaim("unknown", "unmatched@example.invalid"))));
        try
        {
            Assert.Equal(6, responses.Count(response => response.StatusCode == HttpStatusCode.OK));
            Assert.Single(responses, response => response.StatusCode == HttpStatusCode.Conflict);
        }
        finally
        {
            foreach (var response in responses) response.Dispose();
        }
    }
}
