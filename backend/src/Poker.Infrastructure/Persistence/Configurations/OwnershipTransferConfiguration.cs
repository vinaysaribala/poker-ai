using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Poker.Infrastructure.Persistence.Entities;

namespace Poker.Infrastructure.Persistence.Configurations;

public sealed class OwnershipTransferConfiguration : IEntityTypeConfiguration<OwnershipTransferEntity>
{
    public void Configure(EntityTypeBuilder<OwnershipTransferEntity> builder)
    {
        builder.ToTable("ownership_transfers", table =>
        {
            table.HasCheckConstraint("CK_ownership_transfers_state",
                "\"State\" IN ('Pending', 'Accepted', 'Declined', 'Cancelled', 'Superseded')");
            table.HasCheckConstraint("CK_ownership_transfers_expiry", "\"ExpiresAt\" > \"CreatedAt\"");
            table.HasCheckConstraint("CK_ownership_transfers_different_accounts",
                "\"PreviousOwnerAccountId\" <> \"RecipientAccountId\"");
        });
        builder.HasKey(x => x.Id);
        builder.Property(x => x.State).HasMaxLength(16).IsRequired();
        builder.HasIndex(x => new { x.GroupId, x.RecipientAccountId, x.State });
        builder.HasOne<PokerGroupEntity>().WithMany().HasForeignKey(x => x.GroupId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<UserAccountEntity>().WithMany().HasForeignKey(x => x.InitiatorAccountId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<UserAccountEntity>().WithMany().HasForeignKey(x => x.PreviousOwnerAccountId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<UserAccountEntity>().WithMany().HasForeignKey(x => x.RecipientAccountId).OnDelete(DeleteBehavior.Restrict);
    }
}
