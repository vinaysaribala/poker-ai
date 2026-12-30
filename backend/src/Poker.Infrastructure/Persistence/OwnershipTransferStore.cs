using System.Data;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using Poker.Application.Authorization;
using Poker.Domain.Authorization;
using Poker.Infrastructure.Persistence.Entities;

namespace Poker.Infrastructure.Persistence;

public sealed class OwnershipTransferStore(PokerDbContext db, TimeProvider clock) : IOwnershipTransfers
{
    public async Task<OwnershipTransferList?> ListAsync(
        ActorIdentity actor, Guid groupId, CancellationToken cancellationToken)
    {
        var access = await (
            from account in db.UserAccounts.AsNoTracking()
            join membership in db.Memberships.AsNoTracking() on account.Id equals membership.AccountId
            join pokerGroup in db.Groups.AsNoTracking() on membership.GroupId equals pokerGroup.Id
            where account.Issuer == actor.Issuer && account.Subject == actor.Subject
                && account.DeletedAt == null && membership.GroupId == groupId
                && membership.RevokedAt == null && !pokerGroup.IsArchived
            select new { AccountId = account.Id, Membership = membership, Group = pokerGroup })
            .SingleOrDefaultAsync(cancellationToken);
        if (access is null) return null;

        var canTransfer = CanTransfer(access.Membership, access.Group);
        var now = clock.GetUtcNow();
        var candidates = canTransfer
            ? await (from membership in db.Memberships.AsNoTracking()
                     join account in db.UserAccounts.AsNoTracking() on membership.AccountId equals account.Id
                     where membership.GroupId == groupId && membership.RevokedAt == null
                         && membership.Role != GroupRole.Owner && account.DeletedAt == null
                     select new OwnershipTransferCandidate(
                         account.Id,
                         db.Profiles.Where(p => p.GroupId == groupId && p.AccountId == account.Id)
                             .Select(p => p.DisplayName).SingleOrDefault()))
                .ToArrayAsync(cancellationToken)
            : [];
        var requests = await db.OwnershipTransfers.AsNoTracking()
            .Where(x => x.GroupId == groupId && x.State == "Pending" && x.ExpiresAt > now
                && x.OwnerVersion == access.Group.OwnerVersion
                && (canTransfer || x.RecipientAccountId == access.AccountId))
            .OrderBy(x => x.CreatedAt)
            .Select(x => new OwnershipTransferView(
                x.Id, x.RecipientAccountId, x.InitiatorAccountId, x.PreviousOwnerAccountId, x.ExpiresAt))
            .ToArrayAsync(cancellationToken);
        return new(access.AccountId, candidates, requests);
    }

    public async Task<OwnershipTransferResult> CreateAsync(
        ActorIdentity actor, Guid groupId, Guid recipientAccountId,
        string correlationId, CancellationToken cancellationToken)
    {
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted, cancellationToken);
        try
        {
            var group = await LockGroupAsync(groupId, cancellationToken);
            var account = await LockAccountAsync(actor, cancellationToken);
            if (group is null || account is null) return new(MembershipCommandStatus.NotFound);
            var initiator = await LockMembershipAsync(groupId, account.Id, cancellationToken);
            if (initiator is null || !CanTransfer(initiator, group))
                return new(MembershipCommandStatus.Forbidden);
            var owner = await db.Memberships.SingleOrDefaultAsync(
                x => x.GroupId == groupId && x.Role == GroupRole.Owner && x.RevokedAt == null, cancellationToken);
            var recipient = await LockMembershipAsync(groupId, recipientAccountId, cancellationToken);
            var recipientAccount = await LockAccountByIdAsync(recipientAccountId, cancellationToken);
            if (owner is null || recipient is null || recipient.RevokedAt is not null
                || recipient.Role == GroupRole.Owner || recipientAccount is null)
                return new(MembershipCommandStatus.Invalid);

            var now = clock.GetUtcNow();
            if (await db.OwnershipTransfers.AnyAsync(x => x.GroupId == groupId
                && x.RecipientAccountId == recipientAccountId && x.State == "Pending"
                && x.ExpiresAt > now && x.OwnerVersion == group.OwnerVersion, cancellationToken))
                return new(MembershipCommandStatus.Conflict);

            var transfer = new OwnershipTransferEntity
            {
                Id = Guid.NewGuid(),
                GroupId = groupId,
                InitiatorAccountId = account.Id,
                PreviousOwnerAccountId = owner.AccountId,
                RecipientAccountId = recipientAccountId,
                OwnerVersion = group.OwnerVersion,
                CreatedAt = now,
                ExpiresAt = now.AddHours(24),
            };
            db.OwnershipTransfers.Add(transfer);
            db.AuditEvents.Add(Audit(account.Id, groupId, "ownership.transfer.requested", transfer.Id, correlationId));
            await db.SaveChangesAsync(cancellationToken);
            await tx.CommitAsync(cancellationToken);
            return new(MembershipCommandStatus.Succeeded, View(transfer));
        }
        catch (DbUpdateConcurrencyException) { return new(MembershipCommandStatus.Conflict); }
        catch (PostgresException exception) when (IsConflict(exception)) { return new(MembershipCommandStatus.Conflict); }
    }

    public async Task<OwnershipTransferResult> DecideAsync(
        ActorIdentity actor, Guid groupId, Guid transferId, bool accept,
        string correlationId, CancellationToken cancellationToken)
    {
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted, cancellationToken);
        try
        {
            var group = await LockGroupAsync(groupId, cancellationToken);
            var account = await LockAccountAsync(actor, cancellationToken);
            if (group is null || account is null) return new(MembershipCommandStatus.NotFound);
            var transfer = await db.OwnershipTransfers.SingleOrDefaultAsync(
                x => x.Id == transferId && x.GroupId == groupId, cancellationToken);
            if (transfer is null || transfer.RecipientAccountId != account.Id)
                return new(MembershipCommandStatus.NotFound);
            var recipient = await LockMembershipAsync(groupId, account.Id, cancellationToken);
            if (group.IsArchived || recipient is null || recipient.RevokedAt is not null)
                return new(MembershipCommandStatus.Forbidden);
            if (transfer.State != "Pending" || transfer.ExpiresAt <= clock.GetUtcNow()
                || transfer.OwnerVersion != group.OwnerVersion)
                return new(MembershipCommandStatus.Conflict);

            if (accept)
            {
                var previous = await LockMembershipAsync(groupId, transfer.PreviousOwnerAccountId, cancellationToken);
                var initiator = await LockMembershipAsync(groupId, transfer.InitiatorAccountId, cancellationToken);
                var previousAccount = await LockAccountByIdAsync(transfer.PreviousOwnerAccountId, cancellationToken);
                var initiatorAccount = await LockAccountByIdAsync(transfer.InitiatorAccountId, cancellationToken);
                if (previous is null || previous.Role != GroupRole.Owner || previous.RevokedAt is not null
                    || previousAccount is null || initiator is null || initiatorAccount is null
                    || !CanTransfer(initiator, group) || recipient.Role == GroupRole.Owner
                    || group.RealtimeVersion > long.MaxValue - 2)
                    return new(MembershipCommandStatus.Conflict);

                previous.Role = GroupRole.Player;
                previous.OrganizerPermissions = null;
                await db.SaveChangesAsync(cancellationToken);
                recipient.Role = GroupRole.Owner;
                recipient.OrganizerPermissions = null;
                if (!RealtimeOutboxWriter.TryRecord(db, group, "membership", previous.AccountId, 0)
                    || !RealtimeOutboxWriter.TryRecord(db, group, "membership", recipient.AccountId, 0))
                    return new(MembershipCommandStatus.Conflict);
                var others = await db.OwnershipTransfers.Where(x => x.GroupId == groupId
                    && x.Id != transferId && x.State == "Pending").ToListAsync(cancellationToken);
                foreach (var other in others) other.State = "Superseded";
            }

            transfer.State = accept ? "Accepted" : "Declined";
            db.AuditEvents.Add(Audit(account.Id, groupId,
                accept ? "ownership.transfer.accepted" : "ownership.transfer.declined",
                transfer.Id, correlationId));
            await db.SaveChangesAsync(cancellationToken);
            await tx.CommitAsync(cancellationToken);
            return new(MembershipCommandStatus.Succeeded, PreviousOwnerAccountId:
                accept ? transfer.PreviousOwnerAccountId : null);
        }
        catch (DbUpdateConcurrencyException) { return new(MembershipCommandStatus.Conflict); }
        catch (PostgresException exception) when (IsConflict(exception)) { return new(MembershipCommandStatus.Conflict); }
    }

    public async Task<OwnershipTransferResult> CancelAsync(
        ActorIdentity actor, Guid groupId, Guid transferId,
        string correlationId, CancellationToken cancellationToken)
    {
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted, cancellationToken);
        try
        {
            var group = await LockGroupAsync(groupId, cancellationToken);
            var account = await LockAccountAsync(actor, cancellationToken);
            if (group is null || account is null) return new(MembershipCommandStatus.NotFound);
            var membership = await LockMembershipAsync(groupId, account.Id, cancellationToken);
            var transfer = await db.OwnershipTransfers.SingleOrDefaultAsync(
                x => x.Id == transferId && x.GroupId == groupId, cancellationToken);
            if (transfer is null) return new(MembershipCommandStatus.NotFound);
            if (group.IsArchived || membership is null || membership.RevokedAt is not null
                || (membership.Role != GroupRole.Owner
                    && (transfer.InitiatorAccountId != account.Id || !CanTransfer(membership, group))))
                return new(MembershipCommandStatus.Forbidden);
            if (transfer.State != "Pending" || transfer.ExpiresAt <= clock.GetUtcNow())
                return new(MembershipCommandStatus.Conflict);
            transfer.State = "Cancelled";
            db.AuditEvents.Add(Audit(account.Id, groupId, "ownership.transfer.cancelled", transfer.Id, correlationId));
            await db.SaveChangesAsync(cancellationToken);
            await tx.CommitAsync(cancellationToken);
            return new(MembershipCommandStatus.Succeeded);
        }
        catch (DbUpdateConcurrencyException) { return new(MembershipCommandStatus.Conflict); }
        catch (PostgresException exception) when (IsConflict(exception)) { return new(MembershipCommandStatus.Conflict); }
    }

    private static bool CanTransfer(MembershipEntity membership, PokerGroupEntity group) =>
        GroupAuthorizationPolicy.Evaluate(membership.Role, GroupOperation.TransferOwnership,
            group.PlayerEntryMode, membership.OrganizerPermissions,
            membership.RevokedAt is null, group.IsArchived) == GroupAccessDecision.Allowed;

    private Task<PokerGroupEntity?> LockGroupAsync(Guid id, CancellationToken ct) =>
        db.Groups.FromSqlInterpolated($"SELECT * FROM \"poker_groups\" WHERE \"Id\" = {id} FOR UPDATE")
            .SingleOrDefaultAsync(ct);

    private Task<UserAccountEntity?> LockAccountAsync(ActorIdentity actor, CancellationToken ct) =>
        db.UserAccounts.FromSqlInterpolated($"SELECT * FROM \"user_accounts\" WHERE \"Issuer\" = {actor.Issuer} AND \"Subject\" = {actor.Subject} AND \"DeletedAt\" IS NULL FOR UPDATE")
            .SingleOrDefaultAsync(ct);

    private Task<UserAccountEntity?> LockAccountByIdAsync(Guid id, CancellationToken ct) =>
        db.UserAccounts.FromSqlInterpolated($"SELECT * FROM \"user_accounts\" WHERE \"Id\" = {id} AND \"DeletedAt\" IS NULL FOR UPDATE")
            .SingleOrDefaultAsync(ct);

    private Task<MembershipEntity?> LockMembershipAsync(Guid groupId, Guid accountId, CancellationToken ct) =>
        db.Memberships.FromSqlInterpolated($"SELECT * FROM \"memberships\" WHERE \"GroupId\" = {groupId} AND \"AccountId\" = {accountId} FOR UPDATE")
            .SingleOrDefaultAsync(ct);

    private static bool IsConflict(PostgresException exception) =>
        exception.SqlState is PostgresErrorCodes.SerializationFailure or PostgresErrorCodes.DeadlockDetected;

    private static OwnershipTransferView View(OwnershipTransferEntity transfer) =>
        new(transfer.Id, transfer.RecipientAccountId, transfer.InitiatorAccountId,
            transfer.PreviousOwnerAccountId, transfer.ExpiresAt);

    private AuditEventEntity Audit(Guid actorId, Guid groupId, string operation, Guid transferId, string correlationId) =>
        new()
        {
            Id = Guid.NewGuid(),
            ActorAccountId = actorId,
            TargetGroupId = groupId,
            Operation = operation,
            Target = transferId.ToString("N"),
            OccurredAt = clock.GetUtcNow(),
            CorrelationId = correlationId.Length <= 128 ? correlationId : correlationId[..128],
        };
}
