using Poker.Domain.Authorization;

namespace Poker.Application.Authorization;

public sealed record ActorIdentity(string Issuer, string Subject);

public sealed record GroupAccessState(
    Guid AccountId,
    Guid GroupId,
    GroupRole Role,
    bool IsArchived,
    PlayerEntryMode PlayerEntryMode,
    long? OrganizerPermissions,
    long OwnerVersion);

public sealed record GroupAccessView(
    Guid GroupId,
    GroupRole Role,
    bool IsArchived,
    PlayerEntryMode PlayerEntryMode,
    IReadOnlyList<OrganizerPermission> EffectiveOrganizerPermissions,
    IReadOnlyList<GroupOperation> AllowedOperations,
    IReadOnlyList<GroupOperation> OperationsRequiringApproval,
    long OwnerVersion);

public enum MembershipCommandStatus
{
    Succeeded,
    NotFound,
    Forbidden,
    Invalid,
    Conflict,
}

public interface IGroupMembershipStore
{
    Task<GroupAccessState?> GetAccessStateAsync(
        ActorIdentity actor,
        Guid groupId,
        CancellationToken cancellationToken);

    Task<MembershipCommandStatus> UpdateMemberAsync(
        ActorIdentity actor,
        Guid groupId,
        Guid memberAccountId,
        GroupRole role,
        long? organizerPermissions,
        string correlationId,
        CancellationToken cancellationToken);

    Task<MembershipCommandStatus> RevokeMemberAsync(
        ActorIdentity actor,
        Guid groupId,
        Guid memberAccountId,
        string correlationId,
        CancellationToken cancellationToken);

    Task<MembershipCommandStatus> LeaveGroupAsync(
        ActorIdentity actor,
        Guid groupId,
        string correlationId,
        CancellationToken cancellationToken);
}

public interface IGroupMembershipService
{
    Task<GroupAccessView?> GetAccessAsync(
        ActorIdentity actor,
        Guid groupId,
        CancellationToken cancellationToken);

    Task<MembershipCommandStatus> UpdateMemberAsync(
        ActorIdentity actor,
        Guid groupId,
        Guid memberAccountId,
        GroupRole role,
        OrganizerPermission[]? organizerPermissions,
        string correlationId,
        CancellationToken cancellationToken);

    Task<MembershipCommandStatus> RevokeMemberAsync(
        ActorIdentity actor,
        Guid groupId,
        Guid memberAccountId,
        string correlationId,
        CancellationToken cancellationToken);

    Task<MembershipCommandStatus> LeaveGroupAsync(
        ActorIdentity actor,
        Guid groupId,
        string correlationId,
        CancellationToken cancellationToken);
}
