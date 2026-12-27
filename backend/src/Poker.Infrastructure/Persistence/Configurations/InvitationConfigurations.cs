using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Poker.Infrastructure.Persistence.Entities;

namespace Poker.Infrastructure.Persistence.Configurations;

public sealed class InvitationConfiguration : IEntityTypeConfiguration<InvitationEntity>
{
    public void Configure(EntityTypeBuilder<InvitationEntity> builder)
    {
        builder.ToTable("invitations", table =>
            table.HasCheckConstraint("CK_invitations_expiry", "\"ExpiresAt\" > \"CreatedAt\""));
        builder.HasKey(x => x.Id);
        builder.HasAlternateKey(x => new { x.Id, x.GroupId });
        builder.Property(x => x.TokenHash).HasMaxLength(64).IsRequired();
        builder.HasIndex(x => x.TokenHash).IsUnique();
        builder.HasIndex(x => new { x.GroupId, x.CreatedAt });
        builder.HasOne<PokerGroupEntity>().WithMany().HasForeignKey(x => x.GroupId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<ProfileEntity>().WithMany().HasForeignKey(x => new { x.ProfileId, x.GroupId })
            .HasPrincipalKey(x => new { x.Id, x.GroupId }).OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class InvitationRequestConfiguration : IEntityTypeConfiguration<InvitationRequestEntity>
{
    public void Configure(EntityTypeBuilder<InvitationRequestEntity> builder)
    {
        builder.ToTable("invitation_requests", table =>
            table.HasCheckConstraint("CK_invitation_requests_state", "\"State\" BETWEEN 0 AND 3"));
        builder.HasKey(x => x.Id);
        builder.Property(x => x.State).HasConversion<short>();
        builder.Property(x => x.ProofHash).HasMaxLength(64);
        builder.HasIndex(x => new { x.InvitationId, x.AccountId }).IsUnique();
        builder.HasOne<InvitationEntity>().WithMany().HasForeignKey(x => new { x.InvitationId, x.GroupId })
            .HasPrincipalKey(x => new { x.Id, x.GroupId }).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<UserAccountEntity>().WithMany().HasForeignKey(x => x.AccountId).OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class InvitationEmailConfiguration : IEntityTypeConfiguration<InvitationEmailEntity>
{
    public void Configure(EntityTypeBuilder<InvitationEmailEntity> builder)
    {
        builder.ToTable("invitation_emails");
        builder.HasKey(x => x.Id);
        builder.HasIndex(x => new { x.CapturedAt, x.NextAttemptAt });
        builder.Property(x => x.ProtectedMessage).IsRequired();
        builder.HasOne<InvitationEntity>().WithMany().HasForeignKey(x => x.InvitationId).OnDelete(DeleteBehavior.Restrict);
    }
}
