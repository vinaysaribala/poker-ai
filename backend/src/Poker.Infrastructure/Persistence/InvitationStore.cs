using System.Data;
using System.Net.Mail;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Poker.Application.Authorization;
using Poker.Domain.Authorization;
using Poker.Infrastructure.Persistence.Entities;

namespace Poker.Infrastructure.Persistence;

public sealed class InvitationStore(
    PokerDbContext db,
    IGroupMembershipStore memberships,
    IInvitationProtection protection,
    LocalInvitationOptions options,
    TimeProvider clock) : IInvitations
{
    public async Task<InvitationResult<InvitationManagement>> ReadAsync(ActorIdentity actor, Guid groupId, CancellationToken ct)
    {
        if (!options.Enabled) return new(InvitationStatus.Unavailable);
        var access = await memberships.GetAccessStateAsync(actor, groupId, ct);
        if (access is null) return new(InvitationStatus.NotFound);
        if (!CanManage(access.Role, access.PlayerEntryMode, access.OrganizerPermissions, access.IsArchived))
            return new(InvitationStatus.Forbidden);
        var group = await db.Groups.AsNoTracking().SingleAsync(x => x.Id == groupId, ct);
        var invitations = await db.Invitations.AsNoTracking().Where(x => x.GroupId == groupId)
            .OrderByDescending(x => x.CreatedAt)
            .Select(x => new InvitationSummary(x.Id, x.ExpiresAt, x.ProtectedEmail != null, x.RevokedAt != null, x.ConsumedAt != null))
            .ToArrayAsync(ct);
        var now = clock.GetUtcNow();
        var requests = await (
            from request in db.InvitationRequests.AsNoTracking()
            join invitation in db.Invitations.AsNoTracking() on request.InvitationId equals invitation.Id
            join profile in db.Profiles.AsNoTracking() on invitation.ProfileId equals profile.Id into profiles
            from profile in profiles.DefaultIfEmpty()
            where request.GroupId == groupId && request.State == InvitationRequestState.PendingApproval
                && request.ExpiresAt > now && invitation.RevokedAt == null
            select new InvitationRequestSummary(request.Id, request.AccountId,
                request.ClaimProfile && profile != null ? profile.DisplayName : null,
                request.ClaimProfile && profile != null ? profile.Id : (Guid?)null,
                request.ClaimProfile && profile != null ? profile.Version : (long?)null, request.ExpiresAt))
            .ToArrayAsync(ct);
        return new(InvitationStatus.Succeeded, new(group.RequireEmailInvitationApproval, invitations, requests));
    }

    public async Task<InvitationResult<InvitationCreated>> CreateAsync(
        ActorIdentity actor, Guid groupId, CreateInvitationRequest request, string correlationId, CancellationToken ct)
    {
        if (!options.Enabled) return new(InvitationStatus.Unavailable);
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted, ct);
        var group = await LockGroupAsync(groupId, ct);
        var account = await AccountAsync(actor, false, ct);
        var denied = await ManagementDenialAsync(group, account, ct);
        if (denied is not null) return new(denied.Value);
        string? email = null;
        if (request.Email is not null)
        {
            if (!MailAddress.TryCreate(request.Email, out var parsed)
                || parsed.Address != request.Email || request.Email.Length > 254
                || !parsed.Host.EndsWith(".invalid", StringComparison.OrdinalIgnoreCase))
                return new(InvitationStatus.Invalid);
            email = parsed.Address;
        }
        if (request.ProfileId is Guid profileId && !await db.Profiles.AnyAsync(
            x => x.Id == profileId && x.GroupId == groupId && x.AccountId == null, ct))
            return new(InvitationStatus.Conflict);
        var now = clock.GetUtcNow();
        if (await db.Invitations.CountAsync(x => x.GroupId == groupId && x.CreatedAt > now.AddHours(-1), ct) >= 20)
            return new(InvitationStatus.Conflict);
        var token = NewToken();
        var invitation = new InvitationEntity
        {
            Id = Guid.NewGuid(),
            GroupId = groupId,
            ProfileId = request.ProfileId,
            TokenHash = Hash(token),
            ProtectedEmail = email is null ? null : protection.Protect(email),
            CreatedAt = now,
            ExpiresAt = now.AddDays(7),
        };
        db.Invitations.Add(invitation);
        if (email is not null) QueueEmail(invitation, email, "invitation", invitation.Id, token);
        Audit(account!.Id, groupId, "invitation.created", invitation.Id, correlationId);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return new(InvitationStatus.Succeeded, new(invitation.Id, email is null ? token : null, invitation.ExpiresAt));
    }

    public async Task<InvitationResult<bool>> RevokeAsync(
        ActorIdentity actor, Guid groupId, Guid invitationId, string correlationId, CancellationToken ct)
    {
        if (!options.Enabled) return new(InvitationStatus.Unavailable);
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted, ct);
        var group = await LockGroupAsync(groupId, ct);
        var account = await AccountAsync(actor, false, ct);
        var denied = await ManagementDenialAsync(group, account, ct);
        if (denied is not null) return new(denied.Value);
        var invitation = await db.Invitations.SingleOrDefaultAsync(x => x.Id == invitationId && x.GroupId == groupId, ct);
        if (invitation is null) return new(InvitationStatus.NotFound);
        if (invitation.RevokedAt is null)
        {
            invitation.RevokedAt = clock.GetUtcNow();
            Audit(account!.Id, groupId, "invitation.revoked", invitation.Id, correlationId);
            await db.SaveChangesAsync(ct);
        }
        await tx.CommitAsync(ct);
        return new(InvitationStatus.Succeeded, true);
    }

    public async Task<InvitationResult<InvitationPolicyUpdated>> SetPolicyAsync(
        ActorIdentity actor, Guid groupId, InvitationPolicyRequest request, string correlationId, CancellationToken ct)
    {
        if (!options.Enabled) return new(InvitationStatus.Unavailable);
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted, ct);
        var group = await LockGroupAsync(groupId, ct);
        var account = await AccountAsync(actor, false, ct);
        var denied = await ManagementDenialAsync(group, account, ct);
        if (denied is not null) return new(denied.Value);
        var member = await db.Memberships.SingleAsync(x => x.GroupId == groupId && x.AccountId == account!.Id, ct);
        if (member.Role != GroupRole.Owner) return new(InvitationStatus.Forbidden);
        if (group!.SettingsVersion != request.ExpectedVersion
            || group.SettingsVersion == long.MaxValue || group.RealtimeVersion == long.MaxValue)
            return new(InvitationStatus.Conflict);
        group.RequireEmailInvitationApproval = request.RequireEmailApproval;
        group.SettingsVersion++;
        RealtimeOutboxWriter.TryRecord(db, group, "group", group.Id, group.SettingsVersion);
        Audit(account!.Id, groupId, "invitation.policy.updated", groupId, correlationId);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return new(InvitationStatus.Succeeded, new(group.SettingsVersion));
    }

    public async Task<InvitationResult<InvitationAcceptance>> AcceptAsync(
        ActorIdentity actor, AcceptInvitationRequest request, string correlationId, CancellationToken ct)
    {
        if (!options.Enabled) return new(InvitationStatus.Unavailable);
        if (!ValidToken(request.Token)) return new(InvitationStatus.NotFound);
        var hash = Hash(request.Token);
        var snapshot = await db.Invitations.AsNoTracking().SingleOrDefaultAsync(x => x.TokenHash == hash, ct);
        if (snapshot is null) return new(InvitationStatus.NotFound);
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted, ct);
        var group = await LockGroupAsync(snapshot.GroupId, ct);
        var invitation = await db.Invitations.SingleAsync(x => x.Id == snapshot.Id, ct);
        if (group is null || group.IsArchived || !Active(invitation)) return new(InvitationStatus.NotFound);
        if (request.ClaimProfile && invitation.ProfileId is null) return new(InvitationStatus.Invalid);
        var account = await AccountAsync(actor, true, ct);
        if (account is null || account.DeletedAt is not null) return new(InvitationStatus.Forbidden);
        var existing = await db.InvitationRequests.SingleOrDefaultAsync(
            x => x.InvitationId == invitation.Id && x.AccountId == account.Id, ct);
        if (existing is not null) return new(InvitationStatus.Conflict);
        if (await db.InvitationRequests.CountAsync(x => x.InvitationId == invitation.Id, ct) >= 20)
            return new(InvitationStatus.Conflict);
        var acceptance = new InvitationRequestEntity
        {
            Id = Guid.NewGuid(),
            InvitationId = invitation.Id,
            GroupId = group.Id,
            AccountId = account.Id,
            ClaimProfile = request.ClaimProfile,
            State = invitation.ProtectedEmail is null
                ? InvitationRequestState.PendingApproval : InvitationRequestState.AwaitingEmailProof,
            ExpiresAt = clock.GetUtcNow().AddDays(14),
        };
        db.InvitationRequests.Add(acceptance);
        if (invitation.ProtectedEmail is null)
            invitation.ConsumedAt = clock.GetUtcNow();
        else
        {
            var proof = NewToken();
            acceptance.ProofHash = Hash(proof);
            acceptance.ProofExpiresAt = clock.GetUtcNow().AddMinutes(15);
            QueueEmail(invitation, protection.Unprotect(invitation.ProtectedEmail), "email-proof", acceptance.Id, proof);
        }
        Audit(account.Id, group.Id, "invitation.acceptance.requested", acceptance.Id, correlationId);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return new(InvitationStatus.Succeeded, new(acceptance.Id, acceptance.State));
    }

    public async Task<InvitationResult<InvitationAcceptance>> VerifyAsync(
        ActorIdentity actor, VerifyInvitationRequest request, string correlationId, CancellationToken ct)
    {
        if (!options.Enabled) return new(InvitationStatus.Unavailable);
        if (!ValidToken(request.Token)) return new(InvitationStatus.NotFound);
        var snapshot = await db.InvitationRequests.AsNoTracking().SingleOrDefaultAsync(x => x.Id == request.RequestId, ct);
        if (snapshot is null) return new(InvitationStatus.NotFound);
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted, ct);
        var group = await LockGroupAsync(snapshot.GroupId, ct);
        var account = await AccountAsync(actor, false, ct);
        var acceptance = await db.InvitationRequests.SingleAsync(x => x.Id == snapshot.Id, ct);
        var invitation = await db.Invitations.SingleAsync(x => x.Id == acceptance.InvitationId, ct);
        if (group is null || group.IsArchived || account is null || account.DeletedAt is not null || acceptance.AccountId != account.Id
            || acceptance.State != InvitationRequestState.AwaitingEmailProof || !Active(invitation)
            || acceptance.ProofExpiresAt is null || acceptance.ProofExpiresAt <= clock.GetUtcNow()
            || acceptance.ProofHash != Hash(request.Token))
            return new(InvitationStatus.NotFound);
        if (group.RealtimeVersion == long.MaxValue) return new(InvitationStatus.Conflict);
        acceptance.ProofHash = null;
        acceptance.ProofExpiresAt = null;
        invitation.ConsumedAt = clock.GetUtcNow();
        acceptance.State = group.RequireEmailInvitationApproval || acceptance.ClaimProfile
            ? InvitationRequestState.PendingApproval : InvitationRequestState.Accepted;
        if (acceptance.State == InvitationRequestState.Accepted) await GrantMembershipAsync(group, account.Id, ct);
        Audit(account.Id, group.Id, "invitation.email.verified", acceptance.Id, correlationId);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return new(InvitationStatus.Succeeded, new(acceptance.Id, acceptance.State));
    }

    public async Task<InvitationResult<InvitationAcceptance>> DecideAsync(
        ActorIdentity actor, Guid groupId, Guid requestId, DecideInvitationRequest request, string correlationId, CancellationToken ct)
    {
        if (!options.Enabled) return new(InvitationStatus.Unavailable);
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted, ct);
        var group = await LockGroupAsync(groupId, ct);
        var account = await AccountAsync(actor, false, ct);
        var denied = await ManagementDenialAsync(group, account, ct);
        if (denied is not null) return new(denied.Value);
        var acceptance = await db.InvitationRequests.SingleOrDefaultAsync(x => x.Id == requestId && x.GroupId == groupId, ct);
        if (acceptance is null) return new(InvitationStatus.NotFound);
        var invitation = await db.Invitations.SingleAsync(x => x.Id == acceptance.InvitationId, ct);
        if (acceptance.State != InvitationRequestState.PendingApproval || acceptance.ExpiresAt <= clock.GetUtcNow()
            || invitation.RevokedAt is not null || group!.RealtimeVersion == long.MaxValue)
            return new(InvitationStatus.Conflict);
        if (!await db.UserAccounts.AnyAsync(x => x.Id == acceptance.AccountId && x.DeletedAt == null, ct))
            return new(InvitationStatus.Conflict);
        if (request.Approve && acceptance.ClaimProfile)
        {
            if (!request.IdentityVerified || request.ProfileId is null || request.ProfileVersion is null)
                return new(InvitationStatus.Invalid);
            var profile = await db.Profiles.SingleOrDefaultAsync(
                x => x.Id == invitation.ProfileId && x.GroupId == groupId, ct);
            if (profile is null || profile.Id != request.ProfileId || profile.Version != request.ProfileVersion
                || profile.AccountId is not null || profile.Version == long.MaxValue
                || await db.Profiles.AnyAsync(x => x.GroupId == groupId && x.AccountId == acceptance.AccountId, ct))
                return new(InvitationStatus.Conflict);
            profile.AccountId = acceptance.AccountId;
            profile.Version++;
            Audit(account!.Id, groupId, "profile.claim.approved", profile.Id, correlationId);
        }
        acceptance.State = request.Approve ? InvitationRequestState.Accepted : InvitationRequestState.Rejected;
        if (request.Approve) await GrantMembershipAsync(group!, acceptance.AccountId, ct);
        Audit(account!.Id, groupId, request.Approve ? "invitation.approved" : "invitation.rejected", acceptance.Id, correlationId);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return new(InvitationStatus.Succeeded, new(acceptance.Id, acceptance.State));
    }

    private async Task GrantMembershipAsync(PokerGroupEntity group, Guid accountId, CancellationToken ct)
    {
        var member = await db.Memberships.SingleOrDefaultAsync(x => x.GroupId == group.Id && x.AccountId == accountId, ct);
        if (member is null)
            db.Memberships.Add(new MembershipEntity
            {
                Id = Guid.NewGuid(),
                GroupId = group.Id,
                AccountId = accountId,
                Role = GroupRole.Player,
            });
        else if (member.RevokedAt is not null)
        {
            member.RevokedAt = null;
            member.Role = GroupRole.Player;
            member.OrganizerPermissions = null;
        }
        RealtimeOutboxWriter.TryRecord(db, group, "membership", null, 0);
    }

    private async Task<InvitationStatus?> ManagementDenialAsync(PokerGroupEntity? group, UserAccountEntity? account, CancellationToken ct)
    {
        if (group is null || account is null || account.DeletedAt is not null) return InvitationStatus.NotFound;
        var member = await db.Memberships.SingleOrDefaultAsync(x => x.GroupId == group.Id
            && x.AccountId == account.Id && x.RevokedAt == null, ct);
        if (member is null) return InvitationStatus.NotFound;
        return CanManage(member.Role, group.PlayerEntryMode, member.OrganizerPermissions, group.IsArchived)
            ? null : InvitationStatus.Forbidden;
    }

    private static bool CanManage(GroupRole role, PlayerEntryMode entryMode, long? permissions, bool archived) =>
        GroupAuthorizationPolicy.Evaluate(role, GroupOperation.ManageMembers, entryMode, permissions, true, archived)
            == GroupAccessDecision.Allowed;

    private Task<PokerGroupEntity?> LockGroupAsync(Guid groupId, CancellationToken ct) =>
        db.Groups.FromSqlInterpolated($"SELECT * FROM poker_groups WHERE \"Id\" = {groupId} FOR UPDATE")
            .SingleOrDefaultAsync(ct);

    private async Task<UserAccountEntity?> AccountAsync(ActorIdentity actor, bool create, CancellationToken ct)
    {
        if (create)
        {
            var id = Guid.NewGuid();
            await db.Database.ExecuteSqlInterpolatedAsync(
                $"INSERT INTO user_accounts (\"Id\", \"Issuer\", \"Subject\", \"DeletedAt\") VALUES ({id}, {actor.Issuer}, {actor.Subject}, NULL) ON CONFLICT (\"Issuer\", \"Subject\") DO NOTHING", ct);
        }
        return await db.UserAccounts.FromSqlInterpolated(
            $"SELECT * FROM user_accounts WHERE \"Issuer\" = {actor.Issuer} AND \"Subject\" = {actor.Subject} FOR UPDATE")
            .SingleOrDefaultAsync(ct);
    }

    private void QueueEmail(InvitationEntity invitation, string email, string purpose, Guid referenceId, string token) =>
        db.InvitationEmails.Add(new InvitationEmailEntity
        {
            Id = Guid.NewGuid(),
            InvitationId = invitation.Id,
            ProtectedMessage = protection.Protect(JsonSerializer.Serialize(new CapturedInvitationEmail(email, purpose, referenceId, token))),
            CreatedAt = clock.GetUtcNow(),
            NextAttemptAt = clock.GetUtcNow(),
        });

    private bool Active(InvitationEntity invitation) =>
        invitation.RevokedAt is null && invitation.ConsumedAt is null && invitation.ExpiresAt > clock.GetUtcNow();

    private static string NewToken() => Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
    private static bool ValidToken(string? token) => token is { Length: 64 } && token.All(char.IsAsciiHexDigit);
    private static string Hash(string token) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(token)));

    private void Audit(Guid accountId, Guid groupId, string operation, Guid targetId, string correlationId) =>
        db.AuditEvents.Add(new AuditEventEntity
        {
            Id = Guid.NewGuid(),
            ActorAccountId = accountId,
            TargetGroupId = groupId,
            Operation = operation,
            Target = targetId.ToString("N"),
            OccurredAt = clock.GetUtcNow(),
            CorrelationId = correlationId.Length <= 128 ? correlationId : correlationId[..128],
        });
}
