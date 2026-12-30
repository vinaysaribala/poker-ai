using Microsoft.EntityFrameworkCore;
using Poker.Infrastructure.Persistence.Entities;

namespace Poker.Infrastructure.Persistence;

public sealed class PokerDbContext(DbContextOptions<PokerDbContext> options)
    : DbContext(options)
{
    public DbSet<UserAccountEntity> UserAccounts => Set<UserAccountEntity>();
    public DbSet<InvitationEntity> Invitations => Set<InvitationEntity>();
    public DbSet<InvitationRequestEntity> InvitationRequests => Set<InvitationRequestEntity>();
    public DbSet<InvitationEmailEntity> InvitationEmails => Set<InvitationEmailEntity>();
    public DbSet<PokerGroupEntity> Groups => Set<PokerGroupEntity>();
    public DbSet<ProfileEntity> Profiles => Set<ProfileEntity>();
    public DbSet<ProfileClaimEntity> ProfileClaims => Set<ProfileClaimEntity>();
    public DbSet<MembershipEntity> Memberships => Set<MembershipEntity>();
    public DbSet<OwnershipTransferEntity> OwnershipTransfers => Set<OwnershipTransferEntity>();
    public DbSet<GameEntity> Games => Set<GameEntity>();
    public DbSet<GameParticipantEntity> GameParticipants => Set<GameParticipantEntity>();
    public DbSet<FinancialEntryEntity> FinancialEntries => Set<FinancialEntryEntity>();
    public DbSet<ExpenseContributorEntity> ExpenseContributors => Set<ExpenseContributorEntity>();
    public DbSet<GameExpenseDefaultContributorEntity> GameExpenseDefaultContributors =>
        Set<GameExpenseDefaultContributorEntity>();
    public DbSet<FinancialReversalEntity> FinancialReversals => Set<FinancialReversalEntity>();
    public DbSet<ReturnAdjustmentLinkEntity> ReturnAdjustmentLinks => Set<ReturnAdjustmentLinkEntity>();
    public DbSet<SettlementProposalEntity> SettlementProposals => Set<SettlementProposalEntity>();
    public DbSet<SettlementInstructionEntity> SettlementInstructions => Set<SettlementInstructionEntity>();
    public DbSet<SettlementAllocationEntity> SettlementAllocations => Set<SettlementAllocationEntity>();
    public DbSet<FinancialCommandEntity> FinancialCommands => Set<FinancialCommandEntity>();
    public DbSet<AuditEventEntity> AuditEvents => Set<AuditEventEntity>();
    public DbSet<RealtimeOutboxEntity> RealtimeOutbox => Set<RealtimeOutboxEntity>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(PokerDbContext).Assembly);
    }

    public override int SaveChanges(bool acceptAllChangesOnSuccess)
    {
        ValidateAndAdvanceVersions();
        var affectedGroupIds = GetAffectedGroupIds();
        var result = base.SaveChanges(acceptAllChangesOnSuccess);
        ReloadAffectedGroups(affectedGroupIds);
        return result;
    }

    public override Task<int> SaveChangesAsync(
        bool acceptAllChangesOnSuccess,
        CancellationToken cancellationToken = default)
    {
        ValidateAndAdvanceVersions();
        var affectedGroupIds = GetAffectedGroupIds();

        var result = base.SaveChangesAsync(
            acceptAllChangesOnSuccess,
            cancellationToken);
        return ReloadAffectedGroupsAsync(
            result,
            affectedGroupIds,
            cancellationToken);
    }

    private Guid[] GetAffectedGroupIds()
    {
        var membershipIds = ChangeTracker.Entries<MembershipEntity>()
            .Where(entry => entry.State is EntityState.Added
                or EntityState.Modified
                or EntityState.Deleted)
            .Select(entry =>
            {
                var oldGroupId = entry.Property(x => x.GroupId).OriginalValue;
                var newGroupId = entry.Property(x => x.GroupId).CurrentValue;
                return new[] { oldGroupId, newGroupId };
            })
            .SelectMany(ids => ids)
            .Where(id => id != Guid.Empty)
            .Distinct()
            .ToArray();
        var groupIds = ChangeTracker.Entries<PokerGroupEntity>()
            .Where(entry => entry.State is EntityState.Added
                or EntityState.Modified
                or EntityState.Deleted)
            .Select(entry => entry.Entity.Id)
            .ToArray();
        return membershipIds.Concat(groupIds)
            .Where(id => id != Guid.Empty)
            .Distinct()
            .ToArray();
    }

    private void ReloadAffectedGroups(Guid[] affectedGroupIds)
    {
        if (affectedGroupIds.Length == 0)
        {
            return;
        }

        foreach (var groupId in affectedGroupIds)
        {
            var group = Groups.Local.FirstOrDefault(item => item.Id == groupId);
            if (group is not null)
            {
                Entry(group).Reload();
            }
        }
    }

    private async Task<int> ReloadAffectedGroupsAsync(
        Task<int> saveTask,
        Guid[] affectedGroupIds,
        CancellationToken cancellationToken)
    {
        var result = await saveTask;
        if (affectedGroupIds.Length == 0)
        {
            return result;
        }

        var affectedGroups = await Groups
            .Where(group => affectedGroupIds.Contains(group.Id))
            .ToArrayAsync(cancellationToken);
        foreach (var group in affectedGroups)
        {
            await Entry(group).ReloadAsync(cancellationToken);
        }
        return result;
    }

    private void ValidateAndAdvanceVersions()
    {
        foreach (var entry in ChangeTracker.Entries<GameEntity>())
        {
            if (entry.State is not EntityState.Added and not EntityState.Modified)
            {
                continue;
            }

            ValidateCurrency(entry.Entity.CurrencyCode);
            var bits = decimal.GetBits(entry.Entity.BuyInAmount);
            var scale = (bits[3] >> 16) & 0xff;
            if (entry.Entity.BuyInAmount < 0.01m
                || entry.Entity.BuyInAmount > 100_000m
                || scale > 2)
            {
                throw new InvalidOperationException(
                    "Buy-in amount must use two decimal places and stay within 0.01 to 100000.");
            }
            if (entry.Entity.PointsPerBuyIn <= 0
                || entry.Entity.PointsPerBuyIn > 1_000_000
                || entry.Entity.PointsPerBuyIn % 2 != 0)
            {
                throw new InvalidOperationException(
                    "Points per buy-in must be positive, even and no greater than 1000000.");
            }
            if (entry.State == EntityState.Modified)
            {
                entry.Entity.RowVersion++;
            }
        }

        foreach (var entry in ChangeTracker.Entries<PokerGroupEntity>())
        {
            if (entry.State is EntityState.Added or EntityState.Modified)
            {
                ValidateCurrency(entry.Entity.CurrencyCode);
            }
        }
    }

    private static void ValidateCurrency(string currencyCode)
    {
        if (currencyCode is not ("USD" or "INR"))
        {
            throw new InvalidOperationException(
                "Only USD and INR are supported for DB-01.");
        }
    }
}
