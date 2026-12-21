namespace Poker.Domain.Authorization;

public enum GroupRole
{
    Player = 0,
    Organizer = 1,
    Owner = 2,
}

[Flags]
public enum OrganizerPermission : long
{
    None = 0,
    CreateGames = 1L << 0,
    AddPlayersToGames = 1L << 1,
    RecordBuyInsAndReturns = 1L << 2,
    ManageExpenses = 1L << 3,
    MakeFinancialAdjustments = 1L << 4,
    ReverseTransactions = 1L << 5,
    GenerateSettlements = 1L << 6,
    FinalizeSettlements = 1L << 7,
    ShareSettlementInstructions = 1L << 8,
    ReopenSettledGames = 1L << 9,
    ArchiveOrDeleteEligibleGames = 1L << 10,
    ManageMembers = 1L << 11,
    ManageOrganizerPermissions = 1L << 12,
    ChangeGroupSettings = 1L << 13,
    TransferOwnership = 1L << 14,
}

public enum PlayerEntryMode : short
{
    OrganizerOnly = 0,
    ApprovalRequired = 1,
    Direct = 2,
}

public enum GroupOperation
{
    ReadAccess,
    ReadOwnData,
    ReadGroupData,
    CreateGames,
    AddPlayersToGames,
    RecordBuyInsAndReturns,
    RequestBuyInOrReturn,
    ManageExpenses,
    MakeFinancialAdjustments,
    ReverseTransactions,
    GenerateSettlements,
    FinalizeSettlements,
    ShareSettlementInstructions,
    ReopenSettledGames,
    ArchiveOrDeleteEligibleGames,
    ManageMembers,
    ManageOrganizerPermissions,
    ChangeGroupSettings,
    TransferOwnership,
    LeaveGroup,
}

public enum GroupAccessDecision
{
    Denied,
    Allowed,
    RequiresApproval,
}

public static class GroupAuthorizationPolicy
{
    public const OrganizerPermission DefaultOrganizerPermissions =
        OrganizerPermission.CreateGames
        | OrganizerPermission.AddPlayersToGames
        | OrganizerPermission.RecordBuyInsAndReturns
        | OrganizerPermission.ManageExpenses
        | OrganizerPermission.MakeFinancialAdjustments
        | OrganizerPermission.ReverseTransactions
        | OrganizerPermission.GenerateSettlements
        | OrganizerPermission.FinalizeSettlements
        | OrganizerPermission.ShareSettlementInstructions;

    private const OrganizerPermission AllPermissions =
        OrganizerPermission.CreateGames
        | OrganizerPermission.AddPlayersToGames
        | OrganizerPermission.RecordBuyInsAndReturns
        | OrganizerPermission.ManageExpenses
        | OrganizerPermission.MakeFinancialAdjustments
        | OrganizerPermission.ReverseTransactions
        | OrganizerPermission.GenerateSettlements
        | OrganizerPermission.FinalizeSettlements
        | OrganizerPermission.ShareSettlementInstructions
        | OrganizerPermission.ReopenSettledGames
        | OrganizerPermission.ArchiveOrDeleteEligibleGames
        | OrganizerPermission.ManageMembers
        | OrganizerPermission.ManageOrganizerPermissions
        | OrganizerPermission.ChangeGroupSettings
        | OrganizerPermission.TransferOwnership;

    public static bool IsValidOrganizerPermissions(long? permissions)
    {
        return permissions is null
            || permissions >= 0
                && ((OrganizerPermission)permissions.Value & ~AllPermissions)
                    == OrganizerPermission.None;
    }

    public static OrganizerPermission GetEffectivePermissions(
        GroupRole role,
        long? organizerPermissions)
    {
        return role switch
        {
            GroupRole.Owner => AllPermissions,
            GroupRole.Organizer => organizerPermissions is null
                ? DefaultOrganizerPermissions
                : (OrganizerPermission)organizerPermissions.Value,
            _ => OrganizerPermission.None,
        };
    }

    public static GroupAccessDecision Evaluate(
        GroupRole role,
        GroupOperation operation,
        PlayerEntryMode playerEntryMode,
        long? organizerPermissions,
        bool membershipActive,
        bool groupArchived)
    {
        if (!membershipActive
            || !Enum.IsDefined(role)
            || !Enum.IsDefined(operation)
            || !Enum.IsDefined(playerEntryMode)
            || !IsValidOrganizerPermissions(organizerPermissions)
            || (role != GroupRole.Organizer && organizerPermissions is not null))
        {
            return GroupAccessDecision.Denied;
        }

        if (operation is GroupOperation.ReadAccess or GroupOperation.ReadOwnData)
        {
            return GroupAccessDecision.Allowed;
        }

        if (operation == GroupOperation.LeaveGroup)
        {
            return role != GroupRole.Owner
                ? GroupAccessDecision.Allowed
                : GroupAccessDecision.Denied;
        }

        if (operation == GroupOperation.ReadGroupData)
        {
            return role is GroupRole.Owner or GroupRole.Organizer
                ? GroupAccessDecision.Allowed
                : GroupAccessDecision.Denied;
        }

        if (groupArchived)
        {
            return GroupAccessDecision.Denied;
        }

        if (role == GroupRole.Owner)
        {
            return GroupAccessDecision.Allowed;
        }

        if (role == GroupRole.Player)
        {
            return (operation, playerEntryMode) switch
            {
                (GroupOperation.RecordBuyInsAndReturns, PlayerEntryMode.Direct) =>
                    GroupAccessDecision.Allowed,
                (GroupOperation.RequestBuyInOrReturn, PlayerEntryMode.ApprovalRequired) =>
                    GroupAccessDecision.RequiresApproval,
                _ => GroupAccessDecision.Denied,
            };
        }

        if (role != GroupRole.Organizer)
        {
            return GroupAccessDecision.Denied;
        }

        var permission = ToPermission(operation);
        if (permission == OrganizerPermission.None)
        {
            return GroupAccessDecision.Denied;
        }

        var effectivePermissions = organizerPermissions is null
            ? DefaultOrganizerPermissions
            : (OrganizerPermission)organizerPermissions.Value;
        return (effectivePermissions & permission) == permission
            ? GroupAccessDecision.Allowed
            : GroupAccessDecision.Denied;
    }

    private static OrganizerPermission ToPermission(GroupOperation operation)
    {
        return operation switch
        {
            GroupOperation.CreateGames => OrganizerPermission.CreateGames,
            GroupOperation.AddPlayersToGames => OrganizerPermission.AddPlayersToGames,
            GroupOperation.RecordBuyInsAndReturns => OrganizerPermission.RecordBuyInsAndReturns,
            GroupOperation.ManageExpenses => OrganizerPermission.ManageExpenses,
            GroupOperation.MakeFinancialAdjustments =>
                OrganizerPermission.MakeFinancialAdjustments,
            GroupOperation.ReverseTransactions => OrganizerPermission.ReverseTransactions,
            GroupOperation.GenerateSettlements => OrganizerPermission.GenerateSettlements,
            GroupOperation.FinalizeSettlements => OrganizerPermission.FinalizeSettlements,
            GroupOperation.ShareSettlementInstructions =>
                OrganizerPermission.ShareSettlementInstructions,
            GroupOperation.ReopenSettledGames => OrganizerPermission.ReopenSettledGames,
            GroupOperation.ArchiveOrDeleteEligibleGames =>
                OrganizerPermission.ArchiveOrDeleteEligibleGames,
            GroupOperation.ManageMembers => OrganizerPermission.ManageMembers,
            GroupOperation.ManageOrganizerPermissions =>
                OrganizerPermission.ManageOrganizerPermissions,
            GroupOperation.ChangeGroupSettings => OrganizerPermission.ChangeGroupSettings,
            GroupOperation.TransferOwnership => OrganizerPermission.TransferOwnership,
            _ => OrganizerPermission.None,
        };
    }
}
