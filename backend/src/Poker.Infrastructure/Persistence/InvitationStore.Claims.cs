using System.Net.Mail;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Poker.Application.Authorization;
using Poker.Domain.Authorization;
using Poker.Infrastructure.Persistence.Entities;

namespace Poker.Infrastructure.Persistence;

public sealed partial class InvitationStore
{
    private sealed record Match(Guid Id, long Version);
    private sealed record Proof(string Contact, Match[] Matches);
    private sealed record Payload(string TokenHash, long OwnerVersion, Proof[] Proofs);

    private static string? NormalizeContact(string? input)
    {
        var value = input?.Trim();
        if (value is null or "" || value.Length > 254) return null;
        if (value.Length == 12 && value.StartsWith("+120255501", StringComparison.Ordinal)
            && value[10..].All(char.IsAsciiDigit)) return value;
        return MailAddress.TryCreate(value, out var address) && address.Address == value
            && address.Host.EndsWith(".invalid", StringComparison.OrdinalIgnoreCase)
            ? value.ToLowerInvariant() : null;
    }

    private string Seal<T>(T value) => protection.Protect(JsonSerializer.Serialize(value));
    private T Open<T>(string value) => JsonSerializer.Deserialize<T>(protection.Unprotect(value))!;

    private async Task<(PokerGroupEntity Group, Guid Owner)?> OwnerAsync(ActorIdentity actor, Guid groupId, CancellationToken ct)
    {
        if (!options.Enabled) return null;
        var group = await LockGroupAsync(groupId, ct);
        var user = await AccountAsync(actor, false, ct);
        if (group is null || group.IsArchived || user is null || user.DeletedAt != null) return null;
        if (!await db.Memberships.AnyAsync(m => m.GroupId == groupId && m.AccountId == user.Id
            && m.RevokedAt == null && m.Role == GroupRole.Owner, ct)) return null;
        return (group, user.Id);
    }

    private async Task<ProfileEntity[]> CandidatesAsync(Guid groupId, CancellationToken ct) =>
        await db.Profiles.Where(p => p.GroupId == groupId && p.ProtectedClaimContact != null)
            .OrderBy(p => p.Id).ToArrayAsync(ct);

    private Match[] Matches(ProfileEntity[] profiles, string contact) =>
        profiles.Where(p =>
        {
            var details = Open<ClaimContact>(p.ProtectedClaimContact!);
            return details.Email == contact || details.Mobile == contact;
        }).Select(p => new Match(p.Id, p.Version)).ToArray();

    private bool Current(Payload payload, PokerGroupEntity group, ProfileEntity[] profiles) =>
        group.OwnerVersion == payload.OwnerVersion && payload.Proofs.All(proof =>
            proof.Matches.SequenceEqual(Matches(profiles, proof.Contact)));

    private static void Close(ProfileClaimEntity row, string state)
    {
        row.State = state;
        row.ProtectedPayload = "";
        row.ProtectedMessage = null;
    }

    public async Task<InvitationResult<ClaimManagement>> ListClaimsAsync(ActorIdentity actor, Guid groupId, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var access = await OwnerAsync(actor, groupId, ct);
        if (access is null) return new(InvitationStatus.Forbidden);
        var group = access.Value.Group;
        var profiles = await CandidatesAsync(groupId, ct);
        var now = clock.GetUtcNow();
        var pending = await db.ProfileClaims.Where(c => c.GroupId == groupId && c.State == "Pending" && c.ExpiresAt > now)
            .OrderBy(c => c.CreatedAt).ToArrayAsync(ct);
        var requests = new List<PendingClaim>();
        foreach (var row in pending)
        {
            var payload = Open<Payload>(row.ProtectedPayload);
            if (!Current(payload, group, profiles)) continue;
            var ids = payload.Proofs.SelectMany(p => p.Matches).Select(p => p.Id).ToHashSet();
            var candidates = profiles.Where(p => ids.Contains(p.Id) && p.AccountId == null)
                .Select(p => new ClaimCandidate(p.Id, p.DisplayName, p.Version)).ToArray();
            requests.Add(new(row.Id, row.AccountId, candidates, row.ExpiresAt));
        }
        return new(InvitationStatus.Succeeded, new(group.ProtectedClaimCode is null
            ? null : protection.Unprotect(group.ProtectedClaimCode), requests));
    }

    public async Task<InvitationResult<ClaimCode>> RotateCodeAsync(ActorIdentity actor, Guid groupId, string correlation, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var access = await OwnerAsync(actor, groupId, ct);
        if (access is null) return new(InvitationStatus.Forbidden);
        var code = NewToken();
        access.Value.Group.ClaimCodeHash = Hash(code);
        access.Value.Group.ProtectedClaimCode = protection.Protect(code);
        foreach (var row in await db.ProfileClaims.Where(c => c.GroupId == groupId &&
            (c.State == "Challenge" || c.State == "Pending")).ToListAsync(ct))
            Close(row, "Revoked");
        Audit(access.Value.Owner, groupId, "claim.code.rotated", groupId, correlation);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return new(InvitationStatus.Succeeded, new(code));
    }

    public async Task<InvitationResult<bool>> SaveContactAsync(ActorIdentity actor, Guid groupId, Guid profileId,
        SaveClaimContact request, string correlation, CancellationToken ct)
    {
        var email = NormalizeContact(request.Email);
        var mobile = NormalizeContact(request.Mobile);
        if ((!string.IsNullOrWhiteSpace(request.Email) && email?.Contains('@') != true)
            || (!string.IsNullOrWhiteSpace(request.Mobile) && (mobile is null || mobile.Contains('@'))))
            return new(InvitationStatus.Invalid);
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var access = await OwnerAsync(actor, groupId, ct);
        if (access is null) return new(InvitationStatus.Forbidden);
        var profile = await db.Profiles.SingleOrDefaultAsync(p => p.GroupId == groupId && p.Id == profileId, ct);
        if (profile is null) return new(InvitationStatus.NotFound);
        if (profile.Version != request.ExpectedVersion || profile.Version == long.MaxValue)
            return new(InvitationStatus.Conflict);
        profile.ProtectedClaimContact = email == null && mobile == null ? null : Seal(new ClaimContact(email, mobile));
        profile.Version++;
        Audit(access.Value.Owner, groupId, "claim.contact.updated", profileId, correlation);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return new(InvitationStatus.Succeeded, true);
    }

    public async Task<InvitationResult<ClaimReceipt>> StartClaimAsync(ActorIdentity actor, StartClaim request, CancellationToken ct)
    {
        if (!options.Enabled) return new(InvitationStatus.Unavailable);
        var contact = NormalizeContact(request.Contact);
        if (contact is null) return new(InvitationStatus.Invalid);
        var hash = Hash(ValidToken(request.Code) ? request.Code : "");
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var target = await db.Groups.Where(g => g.ClaimCodeHash == hash).Select(g => (Guid?)g.Id).SingleOrDefaultAsync(ct);
        var group = await LockGroupAsync(target ?? Guid.Empty, ct);
        if (group?.ClaimCodeHash != hash || group.IsArchived) group = null;
        var user = await AccountAsync(actor, true, ct);
        if (user is null || user.DeletedAt != null) return new(InvitationStatus.Forbidden);
        var now = clock.GetUtcNow();
        var recent = await db.ProfileClaims.Where(c => c.AccountId == user.Id && c.IsChallenge
                && c.CreatedAt > now.AddMinutes(-10))
            .CountAsync(ct);
        if (recent >= 6) return new(InvitationStatus.Conflict);
        // Echo the same receipt and queue the same synthetic challenge even for unknown codes and contacts.
        var profiles = await CandidatesAsync(group?.Id ?? Guid.Empty, ct);
        var proof = new Proof(contact, Matches(profiles, contact));
        var token = NewToken();
        var id = Guid.NewGuid();
        db.ProfileClaims.Add(new ProfileClaimEntity
        {
            Id = id,
            AccountId = user.Id,
            GroupId = group?.Id,
            ProtectedPayload = Seal(new Payload(Hash(token), group?.OwnerVersion ?? 0, [proof])),
            ProtectedMessage = Seal(new CapturedInvitationEmail(contact, "ProfileClaim", id, token)),
            CreatedAt = now,
            ExpiresAt = now.AddMinutes(10),
        });
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return new(InvitationStatus.Succeeded, new(id));
    }

    public async Task<InvitationResult<bool>> VerifyClaimAsync(ActorIdentity actor, VerifyClaim request, string correlation, CancellationToken ct)
    {
        if (!options.Enabled) return new(InvitationStatus.Unavailable);
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var target = await db.ProfileClaims.Where(c => c.Id == request.RequestId).Select(c => c.GroupId).SingleOrDefaultAsync(ct);
        var group = await LockGroupAsync(target ?? Guid.Empty, ct);
        var user = await AccountAsync(actor, false, ct);
        if (user is null || user.DeletedAt != null) return new(InvitationStatus.Succeeded, false);
        var row = await db.ProfileClaims.SingleOrDefaultAsync(c => c.Id == request.RequestId && c.AccountId == user.Id, ct);
        var now = clock.GetUtcNow();
        if (row is null || row.State != "Challenge" || row.ExpiresAt <= now)
            return new(InvitationStatus.Succeeded, false);
        var payload = Open<Payload>(row.ProtectedPayload);
        var valid = ValidToken(request.Token) && Hash(request.Token) == payload.TokenHash;
        if (!valid)
        {
            if (++row.Attempts >= 5) Close(row, "Locked");
        }
        else
        {
            Close(row, "Verified");
            if (group is { IsArchived: false } && payload.Proofs[0].Matches.Length > 0)
                await SubmitAsync(group, row, payload, now, correlation, ct);
        }
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return new(InvitationStatus.Succeeded, valid);
    }

    private async Task SubmitAsync(PokerGroupEntity group, ProfileClaimEntity challenge, Payload payload,
        DateTimeOffset now, string correlation, CancellationToken ct)
    {
        var profiles = await CandidatesAsync(group.Id, ct);
        if (!Current(payload, group, profiles)) return;
        var prior = await db.ProfileClaims.SingleOrDefaultAsync(c => c.GroupId == group.Id &&
            c.AccountId == challenge.AccountId && c.State == "Pending", ct);
        var proofs = payload.Proofs;
        var expiry = challenge.ExpiresAt;
        if (prior != null)
        {
            var previous = Open<Payload>(prior.ProtectedPayload);
            if (prior.ExpiresAt > now && Current(previous, group, profiles))
            {
                if (previous.Proofs.Any(x => x.Contact == proofs[0].Contact)) return;
                proofs = [.. previous.Proofs, .. proofs];
                if (prior.ExpiresAt < expiry) expiry = prior.ExpiresAt;
            }
            // A new candidate set needs a new decision ID. An open owner screen must not decide it.
            Close(prior, "Superseded");
            await db.SaveChangesAsync(ct);
        }
        var id = Guid.NewGuid();
        db.ProfileClaims.Add(new ProfileClaimEntity
        {
            Id = id,
            GroupId = group.Id,
            AccountId = challenge.AccountId,
            IsChallenge = false,
            State = "Pending",
            CreatedAt = now,
            ExpiresAt = expiry,
            ProtectedPayload = Seal(payload with { TokenHash = "", Proofs = proofs }),
        });
        Audit(challenge.AccountId, group.Id, "profile.claim.requested", id, correlation);
    }

    public async Task<InvitationResult<bool>> DecideClaimAsync(ActorIdentity actor, Guid groupId, Guid requestId,
        ClaimDecision request, string correlation, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var access = await OwnerAsync(actor, groupId, ct);
        if (access is null) return new(InvitationStatus.Forbidden);
        var (group, owner) = access.Value;
        var row = await db.ProfileClaims.SingleOrDefaultAsync(c => c.GroupId == groupId && c.Id == requestId, ct);
        if (row is null || row.State != "Pending" || row.ExpiresAt <= clock.GetUtcNow())
            return new(InvitationStatus.Conflict);
        if (request.Approve)
        {
            if (!request.ConfirmIdentity || request.ProfileId is null || request.ProfileVersion is null)
                return new(InvitationStatus.Invalid);
            var payload = Open<Payload>(row.ProtectedPayload);
            var profiles = await CandidatesAsync(groupId, ct);
            var selected = profiles.SingleOrDefault(p => p.Id == request.ProfileId);
            if (selected is null || selected.Version != request.ProfileVersion || selected.AccountId != null
                || selected.Version == long.MaxValue || group.RealtimeVersion == long.MaxValue
                || !Current(payload, group, profiles)
                || !payload.Proofs.Any(p => p.Matches.Any(m => m.Id == selected.Id))
                || await db.Profiles.AnyAsync(p => p.GroupId == groupId && p.AccountId == row.AccountId, ct)
                || !await db.UserAccounts.AnyAsync(a => a.Id == row.AccountId && a.DeletedAt == null, ct))
                return new(InvitationStatus.Conflict);
            selected.AccountId = row.AccountId;
            selected.Version++;
            await GrantMembershipAsync(group, row.AccountId, ct, true);
            Audit(owner, groupId, "profile.claim.approved", selected.Id, correlation);
        }
        foreach (var proof in await db.ProfileClaims.Where(c => c.GroupId == groupId &&
            c.AccountId == row.AccountId && c.State == "Challenge").ToListAsync(ct))
            Close(proof, "Superseded");
        Close(row, request.Approve ? "Approved" : "Rejected");
        Audit(owner, groupId, request.Approve ? "claim.accepted" : "claim.declined", requestId, correlation);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return new(InvitationStatus.Succeeded, true);
    }
}
