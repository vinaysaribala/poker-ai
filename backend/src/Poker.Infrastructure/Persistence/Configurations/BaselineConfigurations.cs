using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Poker.Domain.Authorization;
using Poker.Infrastructure.Persistence.Entities;

namespace Poker.Infrastructure.Persistence.Configurations;

public sealed class UserAccountConfiguration : IEntityTypeConfiguration<UserAccountEntity>
{
    public void Configure(EntityTypeBuilder<UserAccountEntity> builder)
    {
        builder.ToTable("user_accounts");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Issuer).HasMaxLength(512).IsRequired();
        builder.Property(x => x.Subject).HasMaxLength(512).IsRequired();
        builder.HasIndex(x => new { x.Issuer, x.Subject }).IsUnique();
        builder.Property(x => x.DeletedAt).HasColumnType("timestamp with time zone");
    }
}

public sealed class PokerGroupConfiguration : IEntityTypeConfiguration<PokerGroupEntity>
{
    public void Configure(EntityTypeBuilder<PokerGroupEntity> builder)
    {
        builder.ToTable("poker_groups", table =>
        {
            table.HasCheckConstraint(
                "CK_poker_groups_currency",
                "\"CurrencyCode\" IN ('USD', 'INR')");
            table.HasCheckConstraint(
                "CK_poker_groups_player_entry_mode",
                "\"PlayerEntryMode\" IN (0, 1, 2)");
            table.HasCheckConstraint(
                "CK_poker_groups_default_buy_in",
                "\"DefaultBuyInAmount\" >= 0.01 AND \"DefaultBuyInAmount\" <= 100000 AND scale(\"DefaultBuyInAmount\") <= 2");
            table.HasCheckConstraint(
                "CK_poker_groups_default_points",
                "\"DefaultPointsPerBuyIn\" > 0 AND \"DefaultPointsPerBuyIn\" <= 1000000 AND \"DefaultPointsPerBuyIn\" % 2 = 0");
            table.HasCheckConstraint(
                "CK_poker_groups_settings_version",
                "\"SettingsVersion\" > 0");
            table.HasCheckConstraint(
                "CK_poker_groups_realtime_version",
                "\"RealtimeVersion\" >= 0");
        });

        builder.HasKey(x => x.Id);
        builder.Property(x => x.Name).HasMaxLength(100).IsRequired();
        builder.Property(x => x.CurrencyCode).HasMaxLength(3).IsRequired();
        builder.Property(x => x.TimeZoneId).HasMaxLength(64).IsRequired();
        builder.Property(x => x.DefaultBuyInAmount)
            .HasColumnType("numeric")
            .HasDefaultValue(10m);
        builder.Property(x => x.DefaultPointsPerBuyIn).HasDefaultValue(200L);
        builder.Property(x => x.SettingsVersion).HasDefaultValue(1L).IsConcurrencyToken();
        builder.Property(x => x.PlayerEntryMode)
            .HasConversion<short>()
            .HasDefaultValue(PlayerEntryMode.OrganizerOnly);
        builder.Property(x => x.CreatedAt).HasColumnType("timestamp with time zone");
        builder.Property(x => x.OwnerVersion)
            .IsConcurrencyToken()
            .ValueGeneratedOnAdd()
            .HasDefaultValue(1L);
        builder.Property(x => x.RealtimeVersion).HasDefaultValue(0L);
        builder.HasIndex(x => new { x.IsArchived, x.CreatedAt });
        builder.Property(x => x.ClaimCodeHash).HasMaxLength(64);
        builder.HasIndex(x => x.ClaimCodeHash).IsUnique();
    }
}

public sealed class ProfileConfiguration : IEntityTypeConfiguration<ProfileEntity>
{
    public void Configure(EntityTypeBuilder<ProfileEntity> builder)
    {
        builder.ToTable("profiles", table =>
            table.HasCheckConstraint("CK_profiles_version", "\"Version\" > 0"));
        builder.HasKey(x => x.Id);
        builder.Property(x => x.DisplayName).HasMaxLength(100).IsRequired();
        builder.Property(x => x.Version).HasDefaultValue(1L).IsConcurrencyToken();
        builder.HasAlternateKey(x => new { x.Id, x.GroupId });
        builder.HasIndex(x => new { x.GroupId, x.AccountId })
            .IsUnique()
            .HasFilter("\"AccountId\" IS NOT NULL");
        builder.HasIndex(x => x.GroupId);
        builder.HasOne(x => x.Group)
            .WithMany()
            .HasForeignKey(x => x.GroupId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(x => x.Account)
            .WithMany()
            .HasForeignKey(x => x.AccountId)
            .OnDelete(DeleteBehavior.SetNull);
    }
}

public sealed class MembershipConfiguration : IEntityTypeConfiguration<MembershipEntity>
{
    public void Configure(EntityTypeBuilder<MembershipEntity> builder)
    {
        builder.ToTable("memberships", table =>
        {
            table.HasCheckConstraint(
                "CK_memberships_role",
                "\"Role\" IN (0, 1, 2)");
            table.HasCheckConstraint(
                "CK_memberships_organizer_permissions",
                "\"OrganizerPermissions\" IS NULL OR (\"Role\" = 1 "
                + "AND \"OrganizerPermissions\" >= 0 "
                + "AND (\"OrganizerPermissions\" & ~32767) = 0)");
        });
        builder.HasKey(x => x.Id);
        builder.HasIndex(x => new { x.GroupId, x.AccountId }).IsUnique();
        builder.HasIndex(x => x.GroupId)
            .IsUnique()
            .HasFilter("\"Role\" = 2");
        builder.Property(x => x.OrganizerPermissions).HasColumnType("bigint");
        builder.Property(x => x.RevokedAt).HasColumnType("timestamp with time zone");
        builder.HasOne(x => x.Group)
            .WithMany()
            .HasForeignKey(x => x.GroupId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(x => x.Account)
            .WithMany()
            .HasForeignKey(x => x.AccountId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class GameConfiguration : IEntityTypeConfiguration<GameEntity>
{
    public void Configure(EntityTypeBuilder<GameEntity> builder)
    {
        builder.ToTable("games", table =>
        {
            table.HasCheckConstraint(
                "CK_games_buy_in_cap", "\"BuyInCapHalves\" BETWEEN 1 AND 200000");
            table.HasCheckConstraint(
                "CK_games_currency",
                "\"CurrencyCode\" IN ('USD', 'INR')");
            table.HasCheckConstraint(
                "CK_games_buy_in",
                "\"BuyInAmount\" >= 0.01 AND \"BuyInAmount\" <= 100000 "
                + "AND scale(\"BuyInAmount\") <= 2");
            table.HasCheckConstraint(
                "CK_games_points",
                "\"PointsPerBuyIn\" > 0 AND \"PointsPerBuyIn\" <= 1000000 "
                + "AND (\"PointsPerBuyIn\" % 2) = 0");
        });

        builder.HasKey(x => x.Id);
        builder.Property(x => x.CurrencyCode).HasMaxLength(3).IsRequired();
        builder.Property(x => x.TimeZoneId).HasMaxLength(64).IsRequired();
        builder.Property(x => x.BuyInAmount).HasColumnType("numeric");
        builder.Property(x => x.PointsPerBuyIn);
        builder.Property(x => x.StartedAt).HasColumnType("timestamp with time zone");
        builder.Property(x => x.EndedAt).HasColumnType("timestamp with time zone");
        builder.Property(x => x.ArchivedFromState).HasConversion<short>();
        builder.Property(x => x.RowVersion)
            .IsConcurrencyToken()
            .ValueGeneratedNever();
        builder.HasAlternateKey(x => new { x.Id, x.GroupId });
        builder.HasIndex(x => new { x.GroupId, x.StartedAt, x.Id });
        builder.HasIndex(x => new { x.GroupId, x.State });
        builder.HasOne(x => x.Group)
            .WithMany()
            .HasForeignKey(x => x.GroupId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class GameParticipantConfiguration : IEntityTypeConfiguration<GameParticipantEntity>
{
    public void Configure(EntityTypeBuilder<GameParticipantEntity> builder)
    {
        builder.ToTable("game_participants", table => table.HasCheckConstraint(
            "CK_game_participants_lifecycle_state", "\"LifecycleState\" IN (0, 1, 2, 3)"));
        builder.HasKey(x => x.Id);
        builder.HasIndex(x => new { x.GameId, x.ProfileId }).IsUnique();
        builder.HasIndex(x => new { x.GameId, x.JoinOrder }).IsUnique();
        builder.HasAlternateKey(x => new { x.Id, x.GameId });
        builder.Property(x => x.JoinOrder).HasColumnType("integer");
        builder.Property(x => x.LifecycleState).HasDefaultValue(ParticipantLifecycleState.Unknown);
        builder.HasOne(x => x.Game)
            .WithMany()
            .HasForeignKey(x => new { x.GameId, x.GroupId })
            .HasPrincipalKey(x => new { x.Id, x.GroupId })
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(x => x.Profile)
            .WithMany()
            .HasForeignKey(x => new { x.ProfileId, x.GroupId })
            .HasPrincipalKey(x => new { x.Id, x.GroupId })
            .OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class FinancialEntryConfiguration : IEntityTypeConfiguration<FinancialEntryEntity>
{
    public void Configure(EntityTypeBuilder<FinancialEntryEntity> builder)
    {
        builder.ToTable("financial_entries", table =>
        {
            table.HasCheckConstraint(
                "CK_financial_half_minor", "NOT \"HasHalfMinorUnit\" OR (\"EntryType\" = 0 AND \"MinorUnitAmount\" >= 0)");
            table.HasCheckConstraint(
                "CK_financial_return_purpose",
                "\"ReturnPurpose\" IS NULL OR (\"EntryType\" = 1 AND \"ReturnPurpose\" IN (1, 2))");
            table.HasCheckConstraint(
                "CK_financial_adjustment_linkage",
                "\"AdjustmentLinkage\" IS NULL OR (\"EntryType\" = 3 AND \"AdjustmentLinkage\" IN (1, 2))");
            table.HasCheckConstraint(
                "CK_financial_adjustment_reason",
                "\"AdjustmentReason\" IS NULL OR (\"EntryType\" = 3 AND length(trim(\"AdjustmentReason\")) BETWEEN 1 AND 500)");
            table.HasCheckConstraint(
                "CK_financial_entries_minor_unit_amount",
                "\"MinorUnitAmount\" BETWEEN -9999999999999999 AND 9999999999999999 "
                + "AND scale(\"MinorUnitAmount\") = 0");
            table.HasCheckConstraint(
                "CK_financial_expense_fields",
                "(\"EntryType\" = 2 AND \"MinorUnitAmount\" BETWEEN 1 AND 100000000 "
                + "AND \"PointQuantity\" = 0 AND \"ExpenseDescription\" IS NOT NULL "
                + "AND length(trim(\"ExpenseDescription\")) BETWEEN 1 AND 200) "
                + "OR (\"EntryType\" <> 2 AND \"ExpenseDescription\" IS NULL "
                + "AND \"ExpenseCategory\" IS NULL AND \"ExpenseNote\" IS NULL)");
            table.HasCheckConstraint(
                "CK_financial_expense_default_contributors",
                "\"EntryType\" = 2 OR NOT \"UsesGameDefaultContributors\"");
        });

        builder.HasKey(x => x.Id);
        builder.HasAlternateKey(x => new { x.Id, x.GameId });
        builder.HasAlternateKey(x => new { x.Id, x.GameId, x.EntryType });
        builder.HasAlternateKey(x => new { x.Id, x.GameId, x.ParticipantId, x.EntryType });
        builder.Property(x => x.MinorUnitAmount).HasColumnType("numeric");
        builder.Property(x => x.AdjustmentReason).HasMaxLength(500);
        builder.Property(x => x.ExpenseDescription).HasMaxLength(200);
        builder.Property(x => x.ExpenseCategory).HasMaxLength(64);
        builder.Property(x => x.ExpenseNote).HasMaxLength(500);
        builder.Property(x => x.UsesGameDefaultContributors).HasDefaultValue(false);
        builder.Property(x => x.HasHalfMinorUnit).HasDefaultValue(false);
        builder.Property(x => x.IdempotencyKey).HasMaxLength(128).IsRequired();
        builder.Property(x => x.CorrelationId).HasMaxLength(128).IsRequired();
        builder.Property(x => x.RecordedAt).HasColumnType("timestamp with time zone");
        builder.HasIndex(x => new { x.GameId, x.ParticipantId, x.RecordedAt });
        builder.HasIndex(x => new { x.ActorAccountId, x.IdempotencyKey })
            .IsUnique()
            .HasFilter("\"FinancialCommandId\" IS NULL");
        builder.HasOne<FinancialCommandEntity>()
            .WithMany()
            .HasForeignKey(x => new { x.FinancialCommandId, x.GameId, x.ActorAccountId })
            .HasPrincipalKey(x => new { x.Id, x.GameId, x.ActorAccountId })
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(x => x.Game)
            .WithMany()
            .HasForeignKey(x => x.GameId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(x => x.Participant)
            .WithMany()
            .HasForeignKey(x => new { x.ParticipantId, x.GameId })
            .HasPrincipalKey(x => new { x.Id, x.GameId })
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(x => x.ActorAccount)
            .WithMany()
            .HasForeignKey(x => x.ActorAccountId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class ExpenseContributorConfiguration : IEntityTypeConfiguration<ExpenseContributorEntity>
{
    public void Configure(EntityTypeBuilder<ExpenseContributorEntity> builder)
    {
        builder.ToTable("expense_contributors", table => table.HasCheckConstraint(
            "CK_expense_contributors_share_minor_units", "\"ShareMinorUnits\" >= 0"));
        builder.HasKey(x => new { x.FinancialEntryId, x.ParticipantId });
        builder.HasIndex(x => new { x.GameId, x.ParticipantId });
        builder.Property(x => x.ShareMinorUnits).HasColumnType("bigint");
        builder.HasOne(x => x.FinancialEntry)
            .WithMany(x => x.ExpenseContributors)
            .HasForeignKey(x => new { x.FinancialEntryId, x.GameId })
            .HasPrincipalKey(x => new { x.Id, x.GameId })
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(x => x.Participant)
            .WithMany()
            .HasForeignKey(x => new { x.ParticipantId, x.GameId })
            .HasPrincipalKey(x => new { x.Id, x.GameId })
            .OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class GameExpenseDefaultContributorConfiguration
    : IEntityTypeConfiguration<GameExpenseDefaultContributorEntity>
{
    public void Configure(EntityTypeBuilder<GameExpenseDefaultContributorEntity> builder)
    {
        builder.ToTable("game_expense_default_contributors");
        builder.HasKey(x => new { x.GameId, x.ParticipantId });
        builder.HasIndex(x => new { x.ParticipantId, x.GameId });
        builder.HasOne<GameParticipantEntity>()
            .WithMany()
            .HasForeignKey(x => new { x.ParticipantId, x.GameId })
            .HasPrincipalKey(x => new { x.Id, x.GameId })
            .OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class AuditEventConfiguration : IEntityTypeConfiguration<AuditEventEntity>
{
    public void Configure(EntityTypeBuilder<AuditEventEntity> builder)
    {
        builder.ToTable("audit_events");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Operation).HasMaxLength(100).IsRequired();
        builder.Property(x => x.Target).HasMaxLength(200).IsRequired();
        builder.Property(x => x.CorrelationId).HasMaxLength(128).IsRequired();
        builder.Property(x => x.PayloadFingerprint).HasMaxLength(128);
        builder.Property(x => x.OccurredAt).HasColumnType("timestamp with time zone");
        builder.HasIndex(x => new { x.TargetGroupId, x.OccurredAt });
        builder.HasIndex(x => x.CorrelationId);
        builder.HasOne(x => x.ActorAccount)
            .WithMany()
            .HasForeignKey(x => x.ActorAccountId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(x => x.TargetGroup)
            .WithMany()
            .HasForeignKey(x => x.TargetGroupId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
