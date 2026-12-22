using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Poker.Infrastructure.Persistence.Entities;

namespace Poker.Infrastructure.Persistence.Configurations;

public sealed class RealtimeOutboxConfiguration : IEntityTypeConfiguration<RealtimeOutboxEntity>
{
    public void Configure(EntityTypeBuilder<RealtimeOutboxEntity> builder)
    {
        builder.ToTable("realtime_outbox", table =>
        {
            table.HasCheckConstraint(
                "CK_realtime_outbox_versions",
                "\"GroupVersion\" > 0 AND \"ResourceVersion\" >= 0");
            table.HasCheckConstraint(
                "CK_realtime_outbox_resource_type",
                "\"ResourceType\" IN ('group', 'game', 'membership')");
        });
        builder.HasKey(item => item.Id);
        builder.Property(item => item.ResourceType).HasMaxLength(16).IsRequired();
        builder.Property(item => item.CreatedAt).HasColumnType("timestamp with time zone");
        builder.HasIndex(item => new { item.CreatedAt, item.Id });
        builder.HasOne<PokerGroupEntity>()
            .WithMany()
            .HasForeignKey(item => item.GroupId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
