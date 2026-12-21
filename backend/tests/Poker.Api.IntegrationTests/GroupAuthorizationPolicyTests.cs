using System.Security.Claims;
using Poker.Application.Authorization;
using Poker.Domain.Authorization;

namespace Poker.Api.IntegrationTests;

public sealed class GroupAuthorizationPolicyTests
{
    [Fact]
    public void DefaultRolesRespectTheD126PermissionMatrix()
    {
        var ownerOperations = Enum.GetValues<GroupOperation>()
            .Where(operation => operation != GroupOperation.LeaveGroup)
            .ToHashSet();
        var organizerOperations = new HashSet<GroupOperation>
        {
            GroupOperation.ReadAccess,
            GroupOperation.ReadOwnData,
            GroupOperation.ReadGroupData,
            GroupOperation.CreateGames,
            GroupOperation.AddPlayersToGames,
            GroupOperation.RecordBuyInsAndReturns,
            GroupOperation.ManageExpenses,
            GroupOperation.MakeFinancialAdjustments,
            GroupOperation.ReverseTransactions,
            GroupOperation.GenerateSettlements,
            GroupOperation.FinalizeSettlements,
            GroupOperation.ShareSettlementInstructions,
            GroupOperation.LeaveGroup,
        };
        var playerOperations = new HashSet<GroupOperation>
        {
            GroupOperation.ReadAccess,
            GroupOperation.ReadOwnData,
            GroupOperation.LeaveGroup,
        };

        AssertRoleMatrix(GroupRole.Owner, ownerOperations);
        AssertRoleMatrix(GroupRole.Organizer, organizerOperations);
        AssertRoleMatrix(GroupRole.Player, playerOperations);
    }

    [Fact]
    public void EachDelegatedOrganizerPermissionAuthorizesOnlyItsMappedOperation()
    {
        var permissionOperations = new Dictionary<OrganizerPermission, GroupOperation>
        {
            [OrganizerPermission.CreateGames] = GroupOperation.CreateGames,
            [OrganizerPermission.AddPlayersToGames] = GroupOperation.AddPlayersToGames,
            [OrganizerPermission.RecordBuyInsAndReturns] =
                GroupOperation.RecordBuyInsAndReturns,
            [OrganizerPermission.ManageExpenses] = GroupOperation.ManageExpenses,
            [OrganizerPermission.MakeFinancialAdjustments] =
                GroupOperation.MakeFinancialAdjustments,
            [OrganizerPermission.ReverseTransactions] = GroupOperation.ReverseTransactions,
            [OrganizerPermission.GenerateSettlements] = GroupOperation.GenerateSettlements,
            [OrganizerPermission.FinalizeSettlements] = GroupOperation.FinalizeSettlements,
            [OrganizerPermission.ShareSettlementInstructions] =
                GroupOperation.ShareSettlementInstructions,
            [OrganizerPermission.ReopenSettledGames] = GroupOperation.ReopenSettledGames,
            [OrganizerPermission.ArchiveOrDeleteEligibleGames] =
                GroupOperation.ArchiveOrDeleteEligibleGames,
            [OrganizerPermission.ManageMembers] = GroupOperation.ManageMembers,
            [OrganizerPermission.ManageOrganizerPermissions] =
                GroupOperation.ManageOrganizerPermissions,
            [OrganizerPermission.ChangeGroupSettings] = GroupOperation.ChangeGroupSettings,
            [OrganizerPermission.TransferOwnership] = GroupOperation.TransferOwnership,
        };

        foreach (var (permission, allowedOperation) in permissionOperations)
        {
            var permissions = (long)permission;
            foreach (var operation in Enum.GetValues<GroupOperation>())
            {
                var expected = operation is GroupOperation.ReadAccess
                    or GroupOperation.ReadOwnData
                    or GroupOperation.ReadGroupData
                    or GroupOperation.LeaveGroup
                    || operation == allowedOperation
                    ? GroupAccessDecision.Allowed
                    : GroupAccessDecision.Denied;
                Assert.Equal(
                    expected,
                    GroupAuthorizationPolicy.Evaluate(
                        GroupRole.Organizer,
                        operation,
                        PlayerEntryMode.OrganizerOnly,
                        permissions,
                        membershipActive: true,
                        groupArchived: false));
            }
        }
    }

    [Fact]
    public void PlayerEntryModesDistinguishDirectEntryFromApproval()
    {
        Assert.Equal(
            GroupAccessDecision.Allowed,
            Evaluate(
                GroupRole.Player,
                GroupOperation.RecordBuyInsAndReturns,
                PlayerEntryMode.Direct));
        Assert.Equal(
            GroupAccessDecision.RequiresApproval,
            Evaluate(
                GroupRole.Player,
                GroupOperation.RequestBuyInOrReturn,
                PlayerEntryMode.ApprovalRequired));
        Assert.Equal(
            GroupAccessDecision.Denied,
            Evaluate(
                GroupRole.Player,
                GroupOperation.RecordBuyInsAndReturns,
                PlayerEntryMode.ApprovalRequired));
    }

    [Fact]
    public void ArchivedOwnerlessMembershipKeepsAuthorizedReadsButDeniesWrites()
    {
        var expectedOperations = new HashSet<GroupOperation>
        {
            GroupOperation.ReadAccess,
            GroupOperation.ReadOwnData,
            GroupOperation.ReadGroupData,
            GroupOperation.LeaveGroup,
        };
        foreach (var role in new[] { GroupRole.Player, GroupRole.Organizer })
        {
            foreach (var operation in Enum.GetValues<GroupOperation>())
            {
                Assert.Equal(
                    expectedOperations.Contains(operation)
                        && (role == GroupRole.Organizer
                            || operation != GroupOperation.ReadGroupData)
                        ? GroupAccessDecision.Allowed
                        : GroupAccessDecision.Denied,
                    Evaluate(role, operation, groupArchived: true));
            }
        }
    }

    [Fact]
    public void RevokedMembershipAndInvalidPermissionBitsAreDenied()
    {
        foreach (var operation in Enum.GetValues<GroupOperation>())
        {
            Assert.Equal(
                GroupAccessDecision.Denied,
                GroupAuthorizationPolicy.Evaluate(
                    GroupRole.Player,
                    operation,
                    PlayerEntryMode.OrganizerOnly,
                    organizerPermissions: null,
                    membershipActive: false,
                    groupArchived: false));
        }

        Assert.Equal(
            GroupAccessDecision.Denied,
            GroupAuthorizationPolicy.Evaluate(
                    (GroupRole)99,
                    GroupOperation.ReadOwnData,
                    PlayerEntryMode.OrganizerOnly,
                    organizerPermissions: null,
                    membershipActive: true,
                    groupArchived: false));
        Assert.Equal(
            GroupAccessDecision.Denied,
            GroupAuthorizationPolicy.Evaluate(
                    GroupRole.Owner,
                    (GroupOperation)99,
                    PlayerEntryMode.OrganizerOnly,
                    organizerPermissions: null,
                    membershipActive: true,
                    groupArchived: false));
        Assert.Equal(
            GroupAccessDecision.Denied,
            GroupAuthorizationPolicy.Evaluate(
                    GroupRole.Owner,
                    GroupOperation.ReadAccess,
                    (PlayerEntryMode)99,
                    organizerPermissions: null,
                    membershipActive: true,
                    groupArchived: false));
        Assert.Equal(
            GroupAccessDecision.Denied,
            GroupAuthorizationPolicy.Evaluate(
                    GroupRole.Player,
                    GroupOperation.ReadOwnData,
                    PlayerEntryMode.OrganizerOnly,
                    organizerPermissions: 0,
                    membershipActive: true,
                    groupArchived: false));
        Assert.Equal(
            GroupAccessDecision.Denied,
            GroupAuthorizationPolicy.Evaluate(
                GroupRole.Organizer,
                GroupOperation.CreateGames,
                PlayerEntryMode.OrganizerOnly,
                organizerPermissions: 1L << 30,
                membershipActive: true,
                groupArchived: false));
    }

    [Fact]
    public void ActorIdentityUsesExactlyOneIssuerAndSubjectClaim()
    {
        var principal = new ClaimsPrincipal(new ClaimsIdentity(
        [
            new Claim("iss", "https://issuer.example"),
            new Claim("sub", "synthetic-subject"),
            new Claim("email", "not-an-identity-key@example.invalid"),
        ],
        authenticationType: "Bearer"));

        Assert.Equal(
            new ActorIdentity("https://issuer.example", "synthetic-subject"),
            ActorIdentityResolver.Resolve(principal));

        var duplicateSubject = new ClaimsPrincipal(new ClaimsIdentity(
        [
            new Claim("iss", "https://issuer.example"),
            new Claim("sub", "first"),
            new Claim("sub", "second"),
        ],
        authenticationType: "Bearer"));
        Assert.Null(ActorIdentityResolver.Resolve(duplicateSubject));
    }

    private static GroupAccessDecision Evaluate(
        GroupRole role,
        GroupOperation operation,
        PlayerEntryMode entryMode = PlayerEntryMode.OrganizerOnly,
        bool groupArchived = false) =>
        GroupAuthorizationPolicy.Evaluate(
            role,
            operation,
            entryMode,
            organizerPermissions: null,
            membershipActive: true,
            groupArchived: groupArchived);

    private static void AssertRoleMatrix(
        GroupRole role,
        HashSet<GroupOperation> expectedOperations)
    {
        foreach (var operation in Enum.GetValues<GroupOperation>())
        {
            Assert.Equal(
                expectedOperations.Contains(operation)
                    ? GroupAccessDecision.Allowed
                    : GroupAccessDecision.Denied,
                Evaluate(role, operation));
        }
    }
}
