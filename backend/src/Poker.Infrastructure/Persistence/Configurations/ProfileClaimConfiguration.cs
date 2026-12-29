using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Poker.Infrastructure.Persistence.Entities;

namespace Poker.Infrastructure.Persistence.Configurations;

public sealed class ProfileClaimConfiguration : IEntityTypeConfiguration<ProfileClaimEntity>
{
    public void Configure(EntityTypeBuilder<ProfileClaimEntity> builder)
    {
        builder.ToTable("profile_claims", table =>
        {
            table.HasCheckConstraint("CK_profile_claims_attempts", "\"Attempts\" >= 0");
            table.HasCheckConstraint("CK_profile_claims_pending_group", "\"State\" <> 'Pending' OR \"GroupId\" IS NOT NULL");
        });
        builder.HasKey(x => x.Id);
        builder.Property(x => x.State).HasMaxLength(32).IsRequired();
        builder.HasIndex(x => new { x.GroupId, x.AccountId }).IsUnique().HasFilter("\"State\" = 'Pending'");
        builder.HasIndex(x => new { x.AccountId, x.CreatedAt });
        builder.HasIndex(x => x.CreatedAt).HasFilter("\"ProtectedMessage\" IS NOT NULL");
        builder.HasOne<UserAccountEntity>().WithMany().HasForeignKey(x => x.AccountId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<PokerGroupEntity>().WithMany().HasForeignKey(x => x.GroupId).OnDelete(DeleteBehavior.Restrict);
    }
}
