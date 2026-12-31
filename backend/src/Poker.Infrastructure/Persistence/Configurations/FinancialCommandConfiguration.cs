using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Poker.Infrastructure.Persistence.Entities;

namespace Poker.Infrastructure.Persistence.Configurations;

public sealed class FinancialCommandConfiguration : IEntityTypeConfiguration<FinancialCommandEntity>
{
    public void Configure(EntityTypeBuilder<FinancialCommandEntity> builder)
    {
        builder.ToTable("financial_commands", table =>
        {
            table.HasCheckConstraint("CK_financial_commands_version", "\"ResultVersion\" > 0");
            table.HasCheckConstraint("CK_financial_commands_result_size", "length(\"ResultJson\") <= 32768");
            table.HasCheckConstraint("CK_financial_commands_auto_adjustment_overflow",
                "\"AutoAdjustmentResultJson\" IS NULL OR \"ResultJson\" = '{\"AutoAdjustmentOverflow\":true}'");
        });
        builder.HasKey(command => command.Id);
        builder.HasAlternateKey(command => new { command.Id, command.GameId, command.ActorAccountId });
        builder.Property(command => command.IdempotencyKey).HasMaxLength(128).IsRequired();
        builder.Property(command => command.Fingerprint).HasMaxLength(64).IsRequired();
        builder.Property(command => command.ResultJson).IsRequired();
        builder.Property(command => command.CreatedAt).HasColumnType("timestamp with time zone");
        builder.HasIndex(command => new
        {
            command.GroupId,
            command.GameId,
            command.ActorAccountId,
            command.IdempotencyKey,
        }).IsUnique();
        builder.HasOne<GameEntity>()
            .WithMany()
            .HasForeignKey(command => new { command.GameId, command.GroupId })
            .HasPrincipalKey(game => new { game.Id, game.GroupId })
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<UserAccountEntity>()
            .WithMany()
            .HasForeignKey(command => command.ActorAccountId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
