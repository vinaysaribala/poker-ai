using System.Data;
using Microsoft.EntityFrameworkCore;
using Poker.Application.Authorization;
using Poker.Application.Groups;
using Poker.Domain.Authorization;
using Poker.Infrastructure.Persistence.Entities;

namespace Poker.Infrastructure.Persistence;

public sealed class GroupStore(PokerDbContext db, IGroupMembershipStore membershipStore) : IGroupStore
{
    public async Task<IReadOnlyList<GroupSettings>> ListAsync(ActorIdentity actor, CancellationToken cancellationToken) =>
        await AccessibleGroups(actor).OrderBy(group => group.Name)
            .Select(group => ToSettings(group))
            .ToArrayAsync(cancellationToken);

    public async Task<GroupSettings?> GetAsync(ActorIdentity actor, Guid groupId, CancellationToken cancellationToken) =>
        await AccessibleGroups(actor).Where(group => group.Id == groupId)
            .Select(group => ToSettings(group))
            .SingleOrDefaultAsync(cancellationToken);

    public async Task<GroupResult<GroupSettings>> CreateAsync(ActorIdentity actor, GroupSettingsInput input, string correlationId, CancellationToken cancellationToken)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted, cancellationToken);
        var newAccountId = Guid.NewGuid();
        await db.Database.ExecuteSqlInterpolatedAsync(
            $"INSERT INTO \"user_accounts\" (\"Id\", \"Issuer\", \"Subject\", \"DeletedAt\") VALUES ({newAccountId}, {actor.Issuer}, {actor.Subject}, NULL) ON CONFLICT (\"Issuer\", \"Subject\") DO NOTHING",
            cancellationToken);
        var account = await LockAccountAsync(actor, cancellationToken);
        if (account is null || account.DeletedAt is not null)
            return new(GroupCommandStatus.Forbidden);

        var group = new PokerGroupEntity { Id = Guid.NewGuid(), CreatedAt = DateTimeOffset.UtcNow };
        Apply(group, input);
        db.Groups.Add(group);
        db.Memberships.Add(new MembershipEntity
        {
            Id = Guid.NewGuid(),
            GroupId = group.Id,
            AccountId = account.Id,
            Role = GroupRole.Owner,
        });
        if (!RealtimeOutboxWriter.TryRecord(
            db,
            group,
            "group",
            group.Id,
            group.SettingsVersion))
        {
            return new(GroupCommandStatus.Conflict);
        }
        Audit(account.Id, group.Id, "group.created", group.Id, correlationId);
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return new(GroupCommandStatus.Succeeded, ToSettings(group));
    }

    public async Task<GroupResult<GroupSettings>> UpdateAsync(ActorIdentity actor, Guid groupId, GroupSettingsInput input, string correlationId, CancellationToken cancellationToken)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted, cancellationToken);
        var (group, account, membership) = await LockAccessAsync(actor, groupId, cancellationToken);
        if (group is null || account is null || membership is null)
            return new(GroupCommandStatus.NotFound);
        if (GroupAuthorizationPolicy.Evaluate(membership.Role, GroupOperation.ChangeGroupSettings,
                group.PlayerEntryMode, membership.OrganizerPermissions, true, group.IsArchived) != GroupAccessDecision.Allowed)
            return new(GroupCommandStatus.Forbidden);
        if (group.SettingsVersion != input.ExpectedVersion
            || group.SettingsVersion == long.MaxValue
            || group.RealtimeVersion == long.MaxValue)
            return new(GroupCommandStatus.Conflict);

        Apply(group, input);
        group.SettingsVersion++;
        if (!RealtimeOutboxWriter.TryRecord(
            db,
            group,
            "group",
            group.Id,
            group.SettingsVersion))
        {
            return new(GroupCommandStatus.Conflict);
        }
        Audit(account.Id, group.Id, "group.settings.updated", group.Id, correlationId);
        try
        {
            await db.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            return new(GroupCommandStatus.Conflict);
        }
        return new(GroupCommandStatus.Succeeded, ToSettings(group));
    }

    public async Task<GroupResult<IReadOnlyList<GroupProfile>>> ListProfilesAsync(ActorIdentity actor, Guid groupId, CancellationToken cancellationToken)
    {
        var access = await membershipStore.GetAccessStateAsync(actor, groupId, cancellationToken);
        if (access is null)
            return new(GroupCommandStatus.NotFound);
        if (GroupAuthorizationPolicy.Evaluate(access.Role, GroupOperation.ReadGroupData,
                access.PlayerEntryMode, access.OrganizerPermissions, true, access.IsArchived) != GroupAccessDecision.Allowed)
            return new(GroupCommandStatus.Forbidden);
        var profiles = await db.Profiles.AsNoTracking().Where(profile => profile.GroupId == groupId
                && db.Memberships.Any(membership => membership.GroupId == groupId
                    && membership.RevokedAt == null
                    && (membership.Role == GroupRole.Owner || membership.Role == GroupRole.Organizer)
                    && membership.Account.DeletedAt == null
                    && membership.Account.Issuer == actor.Issuer
                    && membership.Account.Subject == actor.Subject))
            .OrderBy(profile => profile.DisplayName)
            .Select(profile => new GroupProfile(profile.Id, profile.DisplayName, profile.AccountId == null, profile.Version))
            .ToArrayAsync(cancellationToken);
        return new(GroupCommandStatus.Succeeded, profiles);
    }

    public async Task<GroupResult<GroupProfile>> SaveProfileAsync(ActorIdentity actor, Guid groupId, Guid? profileId, string displayName, long? expectedVersion, string correlationId, CancellationToken cancellationToken)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted, cancellationToken);
        var (group, account, membership) = await LockAccessAsync(actor, groupId, cancellationToken);
        if (group is null || account is null || membership is null)
            return new(GroupCommandStatus.NotFound);
        if (group.IsArchived || membership.Role is not (GroupRole.Owner or GroupRole.Organizer))
            return new(GroupCommandStatus.Forbidden);
        if (group.RealtimeVersion == long.MaxValue)
            return new(GroupCommandStatus.Conflict);

        ProfileEntity profile;
        if (profileId is Guid id)
        {
            var existing = await db.Profiles.SingleOrDefaultAsync(
                item => item.Id == id && item.GroupId == groupId, cancellationToken);
            if (existing is null)
                return new(GroupCommandStatus.NotFound);
            if (existing.AccountId is not null)
                return new(GroupCommandStatus.Forbidden);
            if (existing.Version != expectedVersion || existing.Version == long.MaxValue)
                return new(GroupCommandStatus.Conflict);
            profile = existing;
            profile.DisplayName = displayName;
            profile.Version++;
        }
        else
        {
            profile = new ProfileEntity { Id = Guid.NewGuid(), GroupId = groupId, DisplayName = displayName };
            db.Profiles.Add(profile);
        }
        if (!RealtimeOutboxWriter.TryRecord(
            db,
            group,
            "group",
            resourceId: null,
            profile.Version))
        {
            return new(GroupCommandStatus.Conflict);
        }
        Audit(account.Id, groupId, profileId is null ? "profile.created" : "profile.updated", profile.Id, correlationId);
        try
        {
            await db.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            return new(GroupCommandStatus.Conflict);
        }
        return new(GroupCommandStatus.Succeeded, new GroupProfile(profile.Id, profile.DisplayName, true, profile.Version));
    }

    private IQueryable<PokerGroupEntity> AccessibleGroups(ActorIdentity actor) =>
        from pokerGroup in db.Groups.AsNoTracking()
        join membership in db.Memberships.AsNoTracking() on pokerGroup.Id equals membership.GroupId
        join account in db.UserAccounts.AsNoTracking() on membership.AccountId equals account.Id
        where account.Issuer == actor.Issuer && account.Subject == actor.Subject
            && account.DeletedAt == null && membership.RevokedAt == null
        select pokerGroup;

    private async Task<(PokerGroupEntity?, UserAccountEntity?, MembershipEntity?)> LockAccessAsync(
        ActorIdentity actor, Guid groupId, CancellationToken cancellationToken)
    {
        var group = await db.Groups.FromSqlInterpolated(
            $"SELECT * FROM \"poker_groups\" WHERE \"Id\" = {groupId} FOR UPDATE")
            .SingleOrDefaultAsync(cancellationToken);
        if (group is null)
            return (null, null, null);
        var account = await LockAccountAsync(actor, cancellationToken);
        if (account is null || account.DeletedAt is not null)
            return (null, null, null);
        var membership = await db.Memberships.FromSqlInterpolated(
            $"SELECT * FROM \"memberships\" WHERE \"GroupId\" = {groupId} AND \"AccountId\" = {account.Id} FOR UPDATE")
            .SingleOrDefaultAsync(cancellationToken);
        return membership is null || membership.RevokedAt is not null
            ? (null, null, null) : (group, account, membership);
    }

    private Task<UserAccountEntity?> LockAccountAsync(ActorIdentity actor, CancellationToken cancellationToken) =>
        db.UserAccounts.FromSqlInterpolated(
            $"SELECT * FROM \"user_accounts\" WHERE \"Issuer\" = {actor.Issuer} AND \"Subject\" = {actor.Subject} FOR UPDATE")
            .SingleOrDefaultAsync(cancellationToken);

    private static GroupSettings ToSettings(PokerGroupEntity group) =>
        new(group.Id, group.Name, group.CurrencyCode, group.TimeZoneId, group.DefaultBuyInAmount,
            group.DefaultPointsPerBuyIn, group.PlayerEntryMode, group.IsArchived, group.SettingsVersion);

    private static void Apply(PokerGroupEntity group, GroupSettingsInput input)
    {
        group.Name = input.Name!.Trim();
        group.CurrencyCode = input.CurrencyCode!;
        group.TimeZoneId = input.TimeZoneId!;
        group.DefaultBuyInAmount = input.DefaultBuyInAmount!.Value;
        group.DefaultPointsPerBuyIn = input.DefaultPointsPerBuyIn!.Value;
        group.PlayerEntryMode = input.PlayerEntryMode!.Value;
    }

    private void Audit(Guid accountId, Guid groupId, string operation, Guid targetId, string correlationId) =>
        db.AuditEvents.Add(new AuditEventEntity
        {
            Id = Guid.NewGuid(),
            ActorAccountId = accountId,
            TargetGroupId = groupId,
            Operation = operation,
            Target = targetId.ToString("N"),
            OccurredAt = DateTimeOffset.UtcNow,
            CorrelationId = correlationId.Length <= 128 ? correlationId : correlationId[..128],
        });
}
