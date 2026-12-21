using Poker.Domain.Authorization;

namespace Poker.Application.Authorization;

public sealed class GroupMembershipService(IGroupMembershipStore store)
    : IGroupMembershipService
{
    public async Task<GroupAccessView?> GetAccessAsync(
        ActorIdentity actor,
        Guid groupId,
        CancellationToken cancellationToken)
    {
        var state = await store.GetAccessStateAsync(
            actor,
            groupId,
            cancellationToken);
        if (state is null)
        {
            return null;
        }

        var decisions = Enum.GetValues<GroupOperation>()
            .Select(operation => (
                Operation: operation,
                Decision: GroupAuthorizationPolicy.Evaluate(
                    state.Role,
                    operation,
                    state.PlayerEntryMode,
                    state.OrganizerPermissions,
                    membershipActive: true,
                    groupArchived: state.IsArchived)))
            .ToArray();

        return new GroupAccessView(
            state.GroupId,
            state.Role,
            state.IsArchived,
            state.PlayerEntryMode,
            Enum.GetValues<OrganizerPermission>()
                .Where(permission =>
                    permission != OrganizerPermission.None
                    && (GroupAuthorizationPolicy.GetEffectivePermissions(
                        state.Role,
                        state.OrganizerPermissions) & permission) == permission)
                .ToArray(),
            decisions
                .Where(item => item.Decision == GroupAccessDecision.Allowed)
                .Select(item => item.Operation)
                .ToArray(),
            decisions
                .Where(item => item.Decision == GroupAccessDecision.RequiresApproval)
                .Select(item => item.Operation)
                .ToArray(),
            state.OwnerVersion);
    }

    public Task<MembershipCommandStatus> UpdateMemberAsync(
        ActorIdentity actor,
        Guid groupId,
        Guid memberAccountId,
        GroupRole role,
        OrganizerPermission[]? organizerPermissions,
        string correlationId,
        CancellationToken cancellationToken)
    {
        if (!Enum.IsDefined(role)
            || role == GroupRole.Owner
            || (role != GroupRole.Organizer && organizerPermissions is not null))
        {
            return Task.FromResult(MembershipCommandStatus.Invalid);
        }

        long? permissions = null;
        if (organizerPermissions is not null)
        {
            var combined = OrganizerPermission.None;
            foreach (var permission in organizerPermissions)
            {
                if (permission == OrganizerPermission.None
                    || !Enum.IsDefined(permission))
                {
                    return Task.FromResult(MembershipCommandStatus.Invalid);
                }

                combined |= permission;
            }

            permissions = (long)combined;
            if (!GroupAuthorizationPolicy.IsValidOrganizerPermissions(permissions))
            {
                return Task.FromResult(MembershipCommandStatus.Invalid);
            }
        }

        return store.UpdateMemberAsync(
            actor,
            groupId,
            memberAccountId,
            role,
            permissions,
            correlationId,
            cancellationToken);
    }

    public Task<MembershipCommandStatus> LeaveGroupAsync(
        ActorIdentity actor,
        Guid groupId,
        string correlationId,
        CancellationToken cancellationToken) =>
        store.LeaveGroupAsync(
            actor,
            groupId,
            correlationId,
            cancellationToken);

    public Task<MembershipCommandStatus> RevokeMemberAsync(
        ActorIdentity actor,
        Guid groupId,
        Guid memberAccountId,
        string correlationId,
        CancellationToken cancellationToken) =>
        store.RevokeMemberAsync(
            actor,
            groupId,
            memberAccountId,
            correlationId,
            cancellationToken);
}
