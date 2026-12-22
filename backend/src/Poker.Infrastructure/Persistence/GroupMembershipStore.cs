using System.Data;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using Poker.Application.Authorization;
using Poker.Domain.Authorization;
using Poker.Infrastructure.Persistence.Entities;

namespace Poker.Infrastructure.Persistence;

public sealed class GroupMembershipStore(PokerDbContext db) : IGroupMembershipStore
{
    public async Task<GroupAccessState?> GetAccessStateAsync(
        ActorIdentity actor,
        Guid groupId,
        CancellationToken cancellationToken)
    {
        return await (
            from account in db.UserAccounts.AsNoTracking()
            join membership in db.Memberships.AsNoTracking()
                on account.Id equals membership.AccountId
            join pokerGroup in db.Groups.AsNoTracking()
                on membership.GroupId equals pokerGroup.Id
            where account.Issuer == actor.Issuer
                && account.Subject == actor.Subject
                && account.DeletedAt == null
                && membership.GroupId == groupId
                && membership.RevokedAt == null
            select new GroupAccessState(
                account.Id,
                pokerGroup.Id,
                membership.Role,
                pokerGroup.IsArchived,
                pokerGroup.PlayerEntryMode,
                membership.OrganizerPermissions,
                pokerGroup.OwnerVersion))
            .SingleOrDefaultAsync(cancellationToken);
    }

    public async Task<MembershipCommandStatus> UpdateMemberAsync(
        ActorIdentity actor,
        Guid groupId,
        Guid memberAccountId,
        GroupRole role,
        long? organizerPermissions,
        string correlationId,
        CancellationToken cancellationToken)
    {
        if (!GroupAuthorizationPolicy.IsValidOrganizerPermissions(organizerPermissions))
        {
            return MembershipCommandStatus.Invalid;
        }

        await using var transaction = await db.Database.BeginTransactionAsync(
            IsolationLevel.ReadCommitted,
            cancellationToken);
        try
        {
            var group = await LockGroupAsync(groupId, cancellationToken);
            if (group is null)
            {
                return MembershipCommandStatus.NotFound;
            }

            var actorAccount = await LockAccountAsync(actor, cancellationToken);
            if (actorAccount is null)
            {
                return MembershipCommandStatus.NotFound;
            }

            var actorMembership = await LockMembershipAsync(
                groupId,
                actorAccount.Id,
                cancellationToken);
            var targetMembership = await LockMembershipAsync(
                groupId,
                memberAccountId,
                cancellationToken);
            if (actorMembership is null
                || actorMembership.RevokedAt is not null
                || targetMembership is null
                || targetMembership.RevokedAt is not null)
            {
                return MembershipCommandStatus.NotFound;
            }

            var roleChanged = targetMembership.Role != role;
            var permissionsChanged = targetMembership.Role == GroupRole.Organizer
                ? role != GroupRole.Organizer
                    || targetMembership.OrganizerPermissions != organizerPermissions
                : role == GroupRole.Organizer && organizerPermissions is not null;
            var canManageMembers = GroupAuthorizationPolicy.Evaluate(
                actorMembership.Role,
                GroupOperation.ManageMembers,
                group.PlayerEntryMode,
                actorMembership.OrganizerPermissions,
                membershipActive: true,
                groupArchived: group.IsArchived) == GroupAccessDecision.Allowed;
            var canManageOrganizerPermissions = GroupAuthorizationPolicy.Evaluate(
                actorMembership.Role,
                GroupOperation.ManageOrganizerPermissions,
                group.PlayerEntryMode,
                actorMembership.OrganizerPermissions,
                membershipActive: true,
                groupArchived: group.IsArchived) == GroupAccessDecision.Allowed;

            if (targetMembership.Role == GroupRole.Owner)
            {
                return MembershipCommandStatus.Forbidden;
            }

            if (roleChanged && !canManageMembers)
            {
                return MembershipCommandStatus.Forbidden;
            }

            if (permissionsChanged && !canManageOrganizerPermissions)
            {
                return MembershipCommandStatus.Forbidden;
            }

            if (!roleChanged && !permissionsChanged)
            {
                return canManageMembers || canManageOrganizerPermissions
                    ? MembershipCommandStatus.Succeeded
                    : MembershipCommandStatus.Forbidden;
            }

            targetMembership.Role = role;
            targetMembership.OrganizerPermissions =
                role == GroupRole.Organizer ? organizerPermissions : null;

            if (!RealtimeOutboxWriter.TryRecord(
                db,
                group,
                "membership",
                resourceId: null,
                resourceVersion: 0))
            {
                return MembershipCommandStatus.Conflict;
            }

            if (roleChanged)
            {
                db.AuditEvents.Add(CreateAuditEvent(
                    actorAccount.Id,
                    groupId,
                    "membership.role.updated",
                    memberAccountId,
                    correlationId));
            }

            if (permissionsChanged)
            {
                db.AuditEvents.Add(CreateAuditEvent(
                    actorAccount.Id,
                    groupId,
                    "membership.organizer_permissions.updated",
                    memberAccountId,
                    correlationId));
            }

            await db.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return MembershipCommandStatus.Succeeded;
        }
        catch (DbUpdateConcurrencyException)
        {
            return MembershipCommandStatus.Conflict;
        }
        catch (PostgresException exception)
            when (exception.SqlState is PostgresErrorCodes.SerializationFailure
                or PostgresErrorCodes.DeadlockDetected)
        {
            return MembershipCommandStatus.Conflict;
        }
    }

    public async Task<MembershipCommandStatus> LeaveGroupAsync(
        ActorIdentity actor,
        Guid groupId,
        string correlationId,
        CancellationToken cancellationToken)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(
            IsolationLevel.ReadCommitted,
            cancellationToken);
        try
        {
            var group = await LockGroupAsync(groupId, cancellationToken);
            if (group is null)
            {
                return MembershipCommandStatus.NotFound;
            }

            var actorAccount = await LockAccountAsync(actor, cancellationToken);
            if (actorAccount is null)
            {
                return MembershipCommandStatus.NotFound;
            }

            var membership = await LockMembershipAsync(
                groupId,
                actorAccount.Id,
                cancellationToken);
            if (membership is null || membership.RevokedAt is not null)
            {
                return MembershipCommandStatus.NotFound;
            }

            if (GroupAuthorizationPolicy.Evaluate(
                membership.Role,
                GroupOperation.LeaveGroup,
                group.PlayerEntryMode,
                membership.OrganizerPermissions,
                membershipActive: true,
                groupArchived: group.IsArchived) != GroupAccessDecision.Allowed)
            {
                return MembershipCommandStatus.Forbidden;
            }

            membership.RevokedAt = DateTimeOffset.UtcNow;
            if (!RealtimeOutboxWriter.TryRecord(
                db,
                group,
                "membership",
                resourceId: null,
                resourceVersion: 0))
            {
                return MembershipCommandStatus.Conflict;
            }

            db.AuditEvents.Add(CreateAuditEvent(
                actorAccount.Id,
                groupId,
                "membership.left",
                actorAccount.Id,
                correlationId));
            await db.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return MembershipCommandStatus.Succeeded;
        }
        catch (DbUpdateConcurrencyException)
        {
            return MembershipCommandStatus.Conflict;
        }
        catch (PostgresException exception)
            when (exception.SqlState is PostgresErrorCodes.SerializationFailure
                or PostgresErrorCodes.DeadlockDetected)
        {
            return MembershipCommandStatus.Conflict;
        }
    }

    public async Task<MembershipCommandStatus> RevokeMemberAsync(
        ActorIdentity actor,
        Guid groupId,
        Guid memberAccountId,
        string correlationId,
        CancellationToken cancellationToken)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(
            IsolationLevel.ReadCommitted,
            cancellationToken);
        try
        {
            var group = await LockGroupAsync(groupId, cancellationToken);
            if (group is null)
            {
                return MembershipCommandStatus.NotFound;
            }

            var actorAccount = await LockAccountAsync(actor, cancellationToken);
            if (actorAccount is null)
            {
                return MembershipCommandStatus.NotFound;
            }

            var actorMembership = await LockMembershipAsync(
                groupId,
                actorAccount.Id,
                cancellationToken);
            var targetMembership = await LockMembershipAsync(
                groupId,
                memberAccountId,
                cancellationToken);
            if (actorMembership is null
                || actorMembership.RevokedAt is not null
                || targetMembership is null)
            {
                return MembershipCommandStatus.NotFound;
            }

            if (GroupAuthorizationPolicy.Evaluate(
                actorMembership.Role,
                GroupOperation.ManageMembers,
                group.PlayerEntryMode,
                actorMembership.OrganizerPermissions,
                membershipActive: true,
                groupArchived: group.IsArchived) != GroupAccessDecision.Allowed)
            {
                return MembershipCommandStatus.Forbidden;
            }

            if (targetMembership.Role == GroupRole.Owner)
            {
                return MembershipCommandStatus.Forbidden;
            }

            if (targetMembership.RevokedAt is not null)
            {
                return MembershipCommandStatus.Succeeded;
            }

            targetMembership.RevokedAt = DateTimeOffset.UtcNow;
            if (!RealtimeOutboxWriter.TryRecord(
                db,
                group,
                "membership",
                resourceId: null,
                resourceVersion: 0))
            {
                return MembershipCommandStatus.Conflict;
            }

            db.AuditEvents.Add(CreateAuditEvent(
                actorAccount.Id,
                groupId,
                memberAccountId == actorAccount.Id
                    ? "membership.left"
                    : "membership.revoked",
                memberAccountId,
                correlationId));
            await db.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return MembershipCommandStatus.Succeeded;
        }
        catch (DbUpdateConcurrencyException)
        {
            return MembershipCommandStatus.Conflict;
        }
        catch (PostgresException exception)
            when (exception.SqlState is PostgresErrorCodes.SerializationFailure
                or PostgresErrorCodes.DeadlockDetected)
        {
            return MembershipCommandStatus.Conflict;
        }
    }

    private Task<PokerGroupEntity?> LockGroupAsync(
        Guid groupId,
        CancellationToken cancellationToken) =>
        db.Groups
            .FromSqlInterpolated(
                $"SELECT * FROM \"poker_groups\" WHERE \"Id\" = {groupId} FOR UPDATE")
            .SingleOrDefaultAsync(cancellationToken);

    private Task<UserAccountEntity?> LockAccountAsync(
        ActorIdentity actor,
        CancellationToken cancellationToken) =>
        db.UserAccounts
            .FromSqlInterpolated(
                $"SELECT * FROM \"user_accounts\" WHERE \"Issuer\" = {actor.Issuer} AND \"Subject\" = {actor.Subject} AND \"DeletedAt\" IS NULL FOR UPDATE")
            .SingleOrDefaultAsync(cancellationToken);

    private Task<MembershipEntity?> LockMembershipAsync(
        Guid groupId,
        Guid accountId,
        CancellationToken cancellationToken) =>
        db.Memberships
            .FromSqlInterpolated(
                $"SELECT * FROM \"memberships\" WHERE \"GroupId\" = {groupId} AND \"AccountId\" = {accountId} FOR UPDATE")
            .SingleOrDefaultAsync(cancellationToken);

    private static AuditEventEntity CreateAuditEvent(
        Guid actorAccountId,
        Guid groupId,
        string operation,
        Guid targetAccountId,
        string correlationId) =>
        new()
        {
            Id = Guid.NewGuid(),
            ActorAccountId = actorAccountId,
            TargetGroupId = groupId,
            Operation = operation,
            Target = targetAccountId.ToString("N"),
            OccurredAt = DateTimeOffset.UtcNow,
            CorrelationId = correlationId.Length <= 128
                ? correlationId
                : correlationId[..128],
        };
}
