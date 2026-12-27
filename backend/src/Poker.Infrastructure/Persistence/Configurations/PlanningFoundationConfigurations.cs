using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Poker.Infrastructure.Persistence.Entities;

namespace Poker.Infrastructure.Persistence.Configurations;

public sealed class FinancialReversalConfiguration : IEntityTypeConfiguration<FinancialReversalEntity>
{
    public void Configure(EntityTypeBuilder<FinancialReversalEntity> builder)
    {
        builder.ToTable("financial_reversals", table =>
        {
            table.HasCheckConstraint("CK_financial_reversals_types",
                "\"OriginalEntryType\" IN (0, 1, 2, 3) AND \"ReversalEntryType\" = 4");
            table.HasCheckConstraint("CK_financial_reversals_reason",
                "length(trim(\"Reason\")) BETWEEN 1 AND 500");
        });
        builder.HasKey(x => new { x.GameId, x.OriginalEntryId });
        builder.HasIndex(x => x.ReversalEntryId).IsUnique();
        builder.Property(x => x.Reason).HasMaxLength(500).IsRequired();
        builder.HasOne<FinancialEntryEntity>().WithMany()
            .HasForeignKey(x => new { x.OriginalEntryId, x.GameId, x.ParticipantId, x.OriginalEntryType })
            .HasPrincipalKey(x => new { x.Id, x.GameId, x.ParticipantId, x.EntryType })
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<FinancialEntryEntity>().WithMany()
            .HasForeignKey(x => new { x.ReversalEntryId, x.GameId, x.ParticipantId, x.ReversalEntryType })
            .HasPrincipalKey(x => new { x.Id, x.GameId, x.ParticipantId, x.EntryType })
            .OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class ReturnAdjustmentLinkConfiguration : IEntityTypeConfiguration<ReturnAdjustmentLinkEntity>
{
    public void Configure(EntityTypeBuilder<ReturnAdjustmentLinkEntity> builder)
    {
        builder.ToTable("return_adjustment_links", table => table.HasCheckConstraint(
            "CK_return_adjustment_link_types", "\"ReturnEntryType\" = 1 AND \"AdjustmentEntryType\" = 3"));
        builder.HasKey(x => new { x.ReturnEntryId, x.AdjustmentEntryId });
        builder.HasOne<FinancialEntryEntity>().WithMany()
            .HasForeignKey(x => new { x.ReturnEntryId, x.GameId, x.ReturnEntryType })
            .HasPrincipalKey(x => new { x.Id, x.GameId, x.EntryType })
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<FinancialEntryEntity>().WithMany()
            .HasForeignKey(x => new { x.AdjustmentEntryId, x.GameId, x.AdjustmentEntryType })
            .HasPrincipalKey(x => new { x.Id, x.GameId, x.EntryType })
            .OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class SettlementProposalConfiguration : IEntityTypeConfiguration<SettlementProposalEntity>
{
    public void Configure(EntityTypeBuilder<SettlementProposalEntity> builder)
    {
        builder.ToTable("settlement_proposals", table =>
        {
            table.HasCheckConstraint("CK_settlement_proposals_version", "\"SourceGameVersion\" > 0");
            table.HasCheckConstraint("CK_settlement_proposals_status", "\"Status\" IN (0, 1, 2)");
        });
        builder.HasKey(x => x.Id);
        builder.HasAlternateKey(x => new { x.Id, x.GameId });
        builder.HasIndex(x => new { x.GameId, x.SourceGameVersion });
        builder.HasOne<GameEntity>().WithMany().HasForeignKey(x => x.GameId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class SettlementInstructionConfiguration : IEntityTypeConfiguration<SettlementInstructionEntity>
{
    public void Configure(EntityTypeBuilder<SettlementInstructionEntity> builder)
    {
        builder.ToTable("settlement_instructions", table => table.HasCheckConstraint(
            "CK_settlement_instructions_distinct_participants", "\"PayerParticipantId\" <> \"RecipientParticipantId\""));
        builder.HasKey(x => x.Id);
        builder.HasAlternateKey(x => new { x.Id, x.GameId });
        builder.HasIndex(x => new { x.ProposalId, x.PayerParticipantId, x.RecipientParticipantId }).IsUnique();
        builder.HasOne<SettlementProposalEntity>().WithMany()
            .HasForeignKey(x => new { x.ProposalId, x.GameId })
            .HasPrincipalKey(x => new { x.Id, x.GameId }).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<GameParticipantEntity>().WithMany()
            .HasForeignKey(x => new { x.PayerParticipantId, x.GameId })
            .HasPrincipalKey(x => new { x.Id, x.GameId }).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<GameParticipantEntity>().WithMany()
            .HasForeignKey(x => new { x.RecipientParticipantId, x.GameId })
            .HasPrincipalKey(x => new { x.Id, x.GameId }).OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class SettlementAllocationConfiguration : IEntityTypeConfiguration<SettlementAllocationEntity>
{
    public void Configure(EntityTypeBuilder<SettlementAllocationEntity> builder)
    {
        builder.ToTable("settlement_allocations", table =>
        {
            table.HasCheckConstraint("CK_settlement_allocations_amount",
                "\"MinorUnitAmount\" BETWEEN 1 AND 9999999999999999 AND scale(\"MinorUnitAmount\") = 0");
            table.HasCheckConstraint("CK_settlement_allocations_origin", "\"Origin\" IN (0, 1)");
        });
        builder.HasKey(x => x.Id);
        builder.Property(x => x.MinorUnitAmount).HasColumnType("numeric");
        builder.HasOne<SettlementInstructionEntity>().WithMany()
            .HasForeignKey(x => new { x.InstructionId, x.GameId })
            .HasPrincipalKey(x => new { x.Id, x.GameId }).OnDelete(DeleteBehavior.Restrict);
    }
}
