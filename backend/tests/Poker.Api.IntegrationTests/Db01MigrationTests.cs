using Microsoft.EntityFrameworkCore;
using Npgsql;
using System.Data;
using MembershipRole = Poker.Domain.Authorization.GroupRole;
using Poker.Application.Authorization;
using Poker.Domain.Authorization;
using Poker.Infrastructure.Persistence;
using Poker.Infrastructure.Persistence.Entities;

namespace Poker.Api.IntegrationTests;

public sealed class Db01MigrationTests : IAsyncLifetime
{
    private readonly string _databaseName =
        $"poker_ai_db01_{Guid.NewGuid():N}";
    private string _adminConnectionString = "";
    private string _testConnectionString = "";

    public async Task InitializeAsync()
    {
        _adminConnectionString =
            Environment.GetEnvironmentVariable("POKER_TEST_DATABASE")
            ?? "Host=127.0.0.1;Port=5432;Database=poker_ai;Username=poker_ai;Password=poker_ai_local_only";

        await using var admin = new NpgsqlConnection(_adminConnectionString);
        await admin.OpenAsync();

        await using (var command = admin.CreateCommand())
        {
            command.CommandText =
                $"CREATE DATABASE \"{_databaseName}\"";
            await command.ExecuteNonQueryAsync();
        }

        var builder = new NpgsqlConnectionStringBuilder(_adminConnectionString)
        {
            Database = _databaseName,
        };
        _testConnectionString = builder.ConnectionString;
    }

    public async Task DisposeAsync()
    {
        if (string.IsNullOrEmpty(_adminConnectionString))
        {
            return;
        }

        await using var admin = new NpgsqlConnection(_adminConnectionString);
        await admin.OpenAsync();
        await using (var command = admin.CreateCommand())
        {
            command.CommandText =
                $"SELECT pg_terminate_backend(pid) FROM pg_stat_activity "
                + $"WHERE datname = '{_databaseName}' AND pid <> pg_backend_pid();";
            await command.ExecuteNonQueryAsync();
        }
        await using (var command = admin.CreateCommand())
        {
            command.CommandText = $"DROP DATABASE IF EXISTS \"{_databaseName}\"";
            await command.ExecuteNonQueryAsync();
        }
    }

    [Fact]
    public async Task EmptyDatabaseMigratesAndRollsBack()
    {
        await using var db = CreateContext();

        await db.Database.MigrateAsync();
        Assert.True(await db.Database.CanConnectAsync());
        Assert.Contains("audit_events", await AppliedTableNamesAsync(db));
        Assert.Contains("financial_entries", await AppliedTableNamesAsync(db));

        await db.Database.MigrateAsync("0");
        Assert.Empty(await AppliedTableNamesAsync(db));
    }

    [Fact]
    public async Task Auth03RollbackRefusesToDiscardInvitationHistory()
    {
        await using var db = CreateContext();
        await db.Database.MigrateAsync();
        var owner = await SeedAccountAsync(db);
        var group = await SeedGroupAsync(db, owner);
        Assert.False(group.RequireEmailInvitationApproval);
        var invitationId = Guid.NewGuid();
        db.Invitations.Add(new InvitationEntity
        {
            Id = invitationId,
            GroupId = group.Id,
            TokenHash = new string('A', 64),
            CreatedAt = DateTimeOffset.UtcNow,
            ExpiresAt = DateTimeOffset.UtcNow.AddDays(7),
        });
        await db.SaveChangesAsync();
        var failure = await Assert.ThrowsAsync<PostgresException>(() =>
            db.Database.MigrateAsync("20261227170210_Exp02ExpenseAllocation"));
        Assert.Contains("Cannot remove invitation history", failure.MessageText);
        db.ChangeTracker.Clear();
        Assert.Equal(invitationId, (await db.Invitations.SingleAsync()).Id);
        Assert.Contains("20261227201604_Auth03LocalInvitations", await db.Database.GetAppliedMigrationsAsync());
    }

    [Fact]
    public async Task Auth02MigrationPreservesLegacyRoleValuesAndRejectsInvalidPermissionBits()
    {
        await using var db = CreateContext();
        await db.Database.MigrateAsync("20261217224408_Db01InitialBaseline");

        var ownerId = Guid.NewGuid();
        var groupId = Guid.NewGuid();
        await using (var connection = new NpgsqlConnection(_testConnectionString))
        {
            await connection.OpenAsync();
            await using var transaction = await connection.BeginTransactionAsync();
            await using var command = connection.CreateCommand();
            command.Transaction = transaction;
            command.CommandText =
                "INSERT INTO \"user_accounts\" (\"Id\", \"Issuer\", \"Subject\", \"DeletedAt\") "
                + "VALUES (@ownerId, 'synthetic', 'auth02-legacy-owner', NULL)";
            command.Parameters.AddWithValue("ownerId", ownerId);
            await command.ExecuteNonQueryAsync();
            command.Parameters.Clear();

            command.CommandText =
                "INSERT INTO \"poker_groups\" "
                + "(\"Id\", \"Name\", \"CurrencyCode\", \"TimeZoneId\", \"IsArchived\", "
                + "\"OwnerVersion\", \"CreatedAt\") "
                + "VALUES (@groupId, 'Legacy synthetic group', 'USD', 'UTC', FALSE, 1, @createdAt)";
            command.Parameters.AddWithValue("groupId", groupId);
            command.Parameters.AddWithValue("createdAt", DateTimeOffset.UtcNow);
            await command.ExecuteNonQueryAsync();
            command.Parameters.Clear();

            command.CommandText =
                "INSERT INTO \"memberships\" (\"Id\", \"GroupId\", \"AccountId\", \"Role\") "
                + "VALUES (@membershipId, @groupId, @ownerId, 2)";
            command.Parameters.AddWithValue("membershipId", Guid.NewGuid());
            command.Parameters.AddWithValue("groupId", groupId);
            command.Parameters.AddWithValue("ownerId", ownerId);
            await command.ExecuteNonQueryAsync();
            await transaction.CommitAsync();
        }

        await db.Database.MigrateAsync();
        db.ChangeTracker.Clear();

        var migratedGroup = await db.Groups.SingleAsync(item => item.Id == groupId);
        var migratedOwner = await db.Memberships.SingleAsync(
            item => item.GroupId == groupId && item.AccountId == ownerId);
        Assert.Equal(PlayerEntryMode.OrganizerOnly, migratedGroup.PlayerEntryMode);
        Assert.Equal(GroupRole.Owner, migratedOwner.Role);
        Assert.Null(migratedOwner.OrganizerPermissions);
        Assert.Null(migratedOwner.RevokedAt);

        var organizer = await SeedAccountAsync(db);
        db.Memberships.Add(new MembershipEntity
        {
            Id = Guid.NewGuid(),
            GroupId = groupId,
            AccountId = organizer.Id,
            Role = GroupRole.Organizer,
            OrganizerPermissions = 1L << 30,
        });
        var failure = await Assert.ThrowsAsync<DbUpdateException>(
            () => db.SaveChangesAsync());
        var postgres = Assert.IsType<PostgresException>(failure.InnerException);
        Assert.Equal(PostgresErrorCodes.CheckViolation, postgres.SqlState);
        Assert.Equal("CK_memberships_organizer_permissions", postgres.ConstraintName);
    }

    [Fact]
    public async Task GroupAccessIsScopedAndArchivedGroupsRemainReadOnly()
    {
        await using var db = CreateContext();
        await db.Database.MigrateAsync();

        var owner = await SeedAccountAsync(db);
        var player = await SeedAccountAsync(db);
        var archivedOrganizer = await SeedAccountAsync(db);
        var group = await SeedGroupAsync(db, owner);
        db.Memberships.Add(new MembershipEntity
        {
            Id = Guid.NewGuid(),
            GroupId = group.Id,
            AccountId = player.Id,
            Role = GroupRole.Player,
        });

        var archivedGroup = new PokerGroupEntity
        {
            Id = Guid.NewGuid(),
            Name = "Archived synthetic group",
            CurrencyCode = "USD",
            TimeZoneId = "UTC",
            IsArchived = true,
            CreatedAt = DateTimeOffset.UtcNow,
        };
        db.Groups.Add(archivedGroup);
        db.Memberships.Add(new MembershipEntity
        {
            Id = Guid.NewGuid(),
            GroupId = archivedGroup.Id,
            AccountId = player.Id,
            Role = GroupRole.Player,
        });
        db.Memberships.Add(new MembershipEntity
        {
            Id = Guid.NewGuid(),
            GroupId = archivedGroup.Id,
            AccountId = archivedOrganizer.Id,
            Role = GroupRole.Organizer,
            OrganizerPermissions = (long)OrganizerPermission.ManageMembers,
        });
        await db.SaveChangesAsync();

        var store = new GroupMembershipStore(db);
        var service = new GroupMembershipService(store);
        var activeAccess = await service.GetAccessAsync(
            new ActorIdentity(player.Issuer, player.Subject),
            group.Id,
            CancellationToken.None);
        var archivedAccess = await service.GetAccessAsync(
            new ActorIdentity(player.Issuer, player.Subject),
            archivedGroup.Id,
            CancellationToken.None);
        var crossGroupAccess = await service.GetAccessAsync(
            new ActorIdentity(Guid.NewGuid().ToString("N"), "unknown"),
            group.Id,
            CancellationToken.None);

        Assert.NotNull(activeAccess);
        Assert.Contains(GroupOperation.ReadOwnData, activeAccess.AllowedOperations);
        Assert.DoesNotContain(GroupOperation.CreateGames, activeAccess.AllowedOperations);
        Assert.Null(crossGroupAccess);
        Assert.NotNull(archivedAccess);
        Assert.True(archivedAccess.IsArchived);
        Assert.Contains(GroupOperation.ReadOwnData, archivedAccess.AllowedOperations);
        Assert.DoesNotContain(GroupOperation.CreateGames, archivedAccess.AllowedOperations);
        Assert.Equal(
            MembershipCommandStatus.Forbidden,
            await store.RevokeMemberAsync(
                new ActorIdentity(archivedOrganizer.Issuer, archivedOrganizer.Subject),
                archivedGroup.Id,
                player.Id,
                "auth02-archived-write",
                CancellationToken.None));
    }

    [Fact]
    public async Task ConcurrentMemberLeaveAndOwnerRevocationPreserveImmediateRevocationAndAudit()
    {
        await using var setup = CreateContext();
        await setup.Database.MigrateAsync();

        var owner = await SeedAccountAsync(setup);
        var player = await SeedAccountAsync(setup);
        var group = await SeedGroupAsync(setup, owner);
        setup.Memberships.Add(new MembershipEntity
        {
            Id = Guid.NewGuid(),
            GroupId = group.Id,
            AccountId = player.Id,
            Role = GroupRole.Player,
        });
        await setup.SaveChangesAsync();
        setup.ChangeTracker.Clear();

        await using var ownerContext = CreateContext();
        await using var playerContext = CreateContext();
        var ownerStore = new GroupMembershipStore(ownerContext);
        var playerStore = new GroupMembershipStore(playerContext);
        var ownerActor = new ActorIdentity(owner.Issuer, owner.Subject);
        var playerActor = new ActorIdentity(player.Issuer, player.Subject);

        var results = await Task.WhenAll(
            ownerStore.RevokeMemberAsync(
                ownerActor,
                group.Id,
                player.Id,
                "auth02-owner-revoke",
                CancellationToken.None),
            playerStore.LeaveGroupAsync(
                playerActor,
                group.Id,
                "auth02-player-leave",
                CancellationToken.None));

        Assert.Equal(MembershipCommandStatus.Succeeded, results[0]);
        Assert.True(
            results[1] is MembershipCommandStatus.Succeeded
                or MembershipCommandStatus.NotFound);

        await using var verify = CreateContext();
        Assert.Null(await new GroupMembershipStore(verify).GetAccessStateAsync(
            playerActor,
            group.Id,
            CancellationToken.None));
        Assert.Equal(
            1,
            await verify.AuditEvents.CountAsync(item =>
                item.TargetGroupId == group.Id
                && item.Target == player.Id.ToString("N")
                && (item.Operation == "membership.left"
                    || item.Operation == "membership.revoked")));
    }

    [Fact]
    public async Task ActiveGroupRequiresOwnerAndArchivedGroupCanBeOwnerless()
    {
        await using var db = CreateContext();
        await db.Database.MigrateAsync();

        var invalid = new PokerGroupEntity
        {
            Id = Guid.NewGuid(),
            Name = "Invalid synthetic group",
            CurrencyCode = "USD",
            TimeZoneId = "UTC",
            IsArchived = false,
            CreatedAt = DateTimeOffset.UtcNow,
        };
        db.Groups.Add(invalid);
        await Assert.ThrowsAsync<DbUpdateException>(
            () => db.SaveChangesAsync());

        db.ChangeTracker.Clear();
        db.Groups.Add(new PokerGroupEntity
        {
            Id = Guid.NewGuid(),
            Name = "Archived synthetic group",
            CurrencyCode = "USD",
            TimeZoneId = "UTC",
            IsArchived = true,
            CreatedAt = DateTimeOffset.UtcNow,
        });
        await db.SaveChangesAsync();
    }

    [Fact]
    public async Task MembershipAndParticipantUniquenessAreDatabaseEnforced()
    {
        await using var db = CreateContext();
        await db.Database.MigrateAsync();

        var account = new UserAccountEntity
        {
            Id = Guid.NewGuid(),
            Issuer = "synthetic",
            Subject = "unique-membership",
        };
        var group = new PokerGroupEntity
        {
            Id = Guid.NewGuid(),
            Name = "Synthetic group",
            CurrencyCode = "USD",
            TimeZoneId = "UTC",
            IsArchived = false,
            CreatedAt = DateTimeOffset.UtcNow,
        };
        var membership = new MembershipEntity
        {
            Id = Guid.NewGuid(),
            GroupId = group.Id,
            AccountId = account.Id,
            Role = MembershipRole.Owner,
        };
        db.AddRange(account, group, membership);
        await db.SaveChangesAsync();
        db.Memberships.Add(new MembershipEntity
        {
            Id = Guid.NewGuid(),
            GroupId = group.Id,
            AccountId = account.Id,
            Role = MembershipRole.Organizer,
        });
        await Assert.ThrowsAsync<DbUpdateException>(
            () => db.SaveChangesAsync());

        db.ChangeTracker.Clear();
        var profile = new ProfileEntity
        {
            Id = Guid.NewGuid(),
            GroupId = group.Id,
            AccountId = account.Id,
            DisplayName = "Synthetic Player",
        };
        var game = new GameEntity
        {
            Id = Guid.NewGuid(),
            GroupId = group.Id,
            CurrencyCode = "USD",
            TimeZoneId = "UTC",
            State = GameState.Active,
            BuyInAmount = 10m,
            PointsPerBuyIn = 200,
            StartedAt = DateTimeOffset.UtcNow,
        };
        db.AddRange(profile, game);
        await db.SaveChangesAsync();

        var participant = new GameParticipantEntity
        {
            Id = Guid.NewGuid(),
            GameId = game.Id,
            ProfileId = profile.Id,
            GroupId = group.Id,
            JoinOrder = 1,
            IsHost = true,
        };
        db.GameParticipants.Add(participant);
        await db.SaveChangesAsync();
        db.GameParticipants.Add(new GameParticipantEntity
        {
            Id = Guid.NewGuid(),
            GameId = game.Id,
            ProfileId = profile.Id,
            GroupId = group.Id,
            JoinOrder = 2,
            IsHost = false,
        });
        await Assert.ThrowsAsync<DbUpdateException>(
            () => db.SaveChangesAsync());
    }

    [Fact]
    public async Task InvalidCurrencyPrecisionAndRatioAreRejected()
    {
        await using var db = CreateContext();
        await db.Database.MigrateAsync();
        var account = await SeedAccountAsync(db);
        var group = await SeedGroupAsync(db, account);

        var invalidGame = new GameEntity
        {
            Id = Guid.NewGuid(),
            GroupId = group.Id,
            CurrencyCode = "US",
            TimeZoneId = "UTC",
            State = GameState.Active,
            BuyInAmount = 10m,
            PointsPerBuyIn = 200,
            StartedAt = DateTimeOffset.UtcNow,
        };
        db.Games.Add(invalidGame);
        await Assert.ThrowsAsync<InvalidOperationException>(
            () => db.SaveChangesAsync());

        db.ChangeTracker.Clear();
        db.Games.Add(new GameEntity
        {
            Id = Guid.NewGuid(),
            GroupId = group.Id,
            CurrencyCode = "USD",
            TimeZoneId = "UTC",
            State = GameState.Active,
            BuyInAmount = 0.001m,
            PointsPerBuyIn = 200,
            StartedAt = DateTimeOffset.UtcNow,
        });
        await Assert.ThrowsAsync<InvalidOperationException>(
            () => db.SaveChangesAsync());

        db.ChangeTracker.Clear();
        db.Games.Add(new GameEntity
        {
            Id = Guid.NewGuid(),
            GroupId = group.Id,
            CurrencyCode = "USD",
            TimeZoneId = "UTC",
            State = GameState.Active,
            BuyInAmount = 10m,
            PointsPerBuyIn = 0,
            StartedAt = DateTimeOffset.UtcNow,
        });
        await Assert.ThrowsAsync<InvalidOperationException>(
            () => db.SaveChangesAsync());
    }

    [Fact]
    public async Task ConcurrentDuplicateIdempotencyKeysCommitOnce()
    {
        await using var db = CreateContext();
        await db.Database.MigrateAsync();
        var account = await SeedAccountAsync(db);
        var group = await SeedGroupAsync(db, account);
        var profile = new ProfileEntity
        {
            Id = Guid.NewGuid(),
            GroupId = group.Id,
            AccountId = account.Id,
            DisplayName = "Concurrent Synthetic Player",
        };
        var game = new GameEntity
        {
            Id = Guid.NewGuid(),
            GroupId = group.Id,
            CurrencyCode = "USD",
            TimeZoneId = "UTC",
            State = GameState.Active,
            BuyInAmount = 10m,
            PointsPerBuyIn = 200,
            StartedAt = DateTimeOffset.UtcNow,
        };
        db.AddRange(profile, game);
        await db.SaveChangesAsync();
        var participant = new GameParticipantEntity
        {
            Id = Guid.NewGuid(),
            GameId = game.Id,
            ProfileId = profile.Id,
            GroupId = group.Id,
            JoinOrder = 1,
            IsHost = true,
        };
        db.GameParticipants.Add(participant);
        await db.SaveChangesAsync();

        async Task<Exception?> InsertAsync()
        {
            await using var concurrentDb = CreateContext();
            try
            {
                concurrentDb.FinancialEntries.Add(new FinancialEntryEntity
                {
                    Id = Guid.NewGuid(),
                    GameId = game.Id,
                    ParticipantId = participant.Id,
                    EntryType = FinancialEntryType.BuyIn,
                    MinorUnitAmount = 1000,
                    PointQuantity = 200,
                    IdempotencyKey = "concurrent-synthetic-key",
                    CorrelationId = Guid.NewGuid().ToString("N"),
                    ActorAccountId = account.Id,
                    RecordedAt = DateTimeOffset.UtcNow,
                });
                await concurrentDb.SaveChangesAsync();
                return null;
            }
            catch (Exception exception)
            {
                return exception;
            }
        }

        var exceptions = await Task.WhenAll(InsertAsync(), InsertAsync());
        var postgresExceptions = exceptions
            .OfType<DbUpdateException>()
            .Select(exception => exception.InnerException)
            .OfType<PostgresException>()
            .ToArray();

        Assert.Equal(1, postgresExceptions.Count(
            exception => exception.SqlState == "23505"
                && exception.ConstraintName
                    == "IX_financial_entries_ActorAccountId_IdempotencyKey"));
        Assert.Equal(1, exceptions.Count(exception => exception is null));
        Assert.All(exceptions.Where(exception => exception is not null),
            exception => Assert.IsAssignableFrom<DbUpdateException>(exception));
        await using var verify = CreateContext();
        Assert.Equal(
            1,
            await verify.FinancialEntries.CountAsync(
                entry => entry.IdempotencyKey == "concurrent-synthetic-key"));
    }

    [Fact]
    public async Task CrossGroupParticipantAndCrossGameEntryReferencesAreRejected()
    {
        await using var db = CreateContext();
        await db.Database.MigrateAsync();

        var account = await SeedAccountAsync(db);
        var groupA = await SeedGroupAsync(db, account, "Group A");
        var groupB = await SeedGroupAsync(db, account, "Group B");

        var profileA = new ProfileEntity
        {
            Id = Guid.NewGuid(),
            GroupId = groupA.Id,
            AccountId = account.Id,
            DisplayName = "Profile A",
        };
        var profileB = new ProfileEntity
        {
            Id = Guid.NewGuid(),
            GroupId = groupB.Id,
            AccountId = account.Id,
            DisplayName = "Profile B",
        };
        var gameA = new GameEntity
        {
            Id = Guid.NewGuid(),
            GroupId = groupA.Id,
            CurrencyCode = "USD",
            TimeZoneId = "UTC",
            State = GameState.Active,
            BuyInAmount = 10m,
            PointsPerBuyIn = 200,
            StartedAt = DateTimeOffset.UtcNow,
        };
        db.AddRange(profileA, profileB, gameA);
        await db.SaveChangesAsync();

        db.GameParticipants.Add(new GameParticipantEntity
        {
            Id = Guid.NewGuid(),
            GameId = gameA.Id,
            ProfileId = profileA.Id,
            GroupId = groupB.Id,
            JoinOrder = 1,
            IsHost = true,
        });
        var gameMismatch = await Assert.ThrowsAsync<DbUpdateException>(
            () => db.SaveChangesAsync());
        var gameMismatchPostgres = Assert.IsType<PostgresException>(
            gameMismatch.InnerException);
        Assert.Equal("23503", gameMismatchPostgres.SqlState);
        Assert.Equal(
            "FK_game_participants_games_GameId_GroupId",
            gameMismatchPostgres.ConstraintName);

        db.ChangeTracker.Clear();
        db.GameParticipants.Add(new GameParticipantEntity
        {
            Id = Guid.NewGuid(),
            GameId = gameA.Id,
            ProfileId = profileB.Id,
            GroupId = groupA.Id,
            JoinOrder = 1,
            IsHost = true,
        });
        var mismatch = await Assert.ThrowsAsync<DbUpdateException>(
            () => db.SaveChangesAsync());
        var mismatchPostgres = Assert.IsType<PostgresException>(
            mismatch.InnerException);
        Assert.Equal("23503", mismatchPostgres.SqlState);
        Assert.Equal(
            "FK_game_participants_profiles_ProfileId_GroupId",
            mismatchPostgres.ConstraintName);

        db.ChangeTracker.Clear();
        var validParticipant = new GameParticipantEntity
        {
            Id = Guid.NewGuid(),
            GameId = gameA.Id,
            ProfileId = profileA.Id,
            GroupId = groupA.Id,
            JoinOrder = 1,
            IsHost = true,
        };
        db.GameParticipants.Add(validParticipant);
        await db.SaveChangesAsync();

        var gameB = new GameEntity
        {
            Id = Guid.NewGuid(),
            GroupId = groupB.Id,
            CurrencyCode = "USD",
            TimeZoneId = "UTC",
            State = GameState.Active,
            BuyInAmount = 10m,
            PointsPerBuyIn = 200,
            StartedAt = DateTimeOffset.UtcNow,
        };
        db.GameParticipants.Add(new GameParticipantEntity
        {
            Id = Guid.NewGuid(),
            GameId = gameB.Id,
            ProfileId = profileB.Id,
            GroupId = groupB.Id,
            JoinOrder = 1,
            IsHost = false,
        });
        db.Games.Add(gameB);
        await db.SaveChangesAsync();

        db.ChangeTracker.Clear();
        db.FinancialEntries.Add(new FinancialEntryEntity
        {
            Id = Guid.NewGuid(),
            GameId = gameB.Id,
            ParticipantId = validParticipant.Id,
            EntryType = FinancialEntryType.BuyIn,
            MinorUnitAmount = 1000,
            PointQuantity = 200,
            IdempotencyKey = "cross-game",
            CorrelationId = Guid.NewGuid().ToString("N"),
            ActorAccountId = account.Id,
            RecordedAt = DateTimeOffset.UtcNow,
        });
        var crossGame = await Assert.ThrowsAsync<DbUpdateException>(
            () => db.SaveChangesAsync());
        var crossGamePostgres = Assert.IsType<PostgresException>(
            crossGame.InnerException);
        Assert.Equal("23503", crossGamePostgres.SqlState);
        Assert.Equal(
            "FK_financial_entries_game_participants_ParticipantId_GameId",
            crossGamePostgres.ConstraintName);

        await using var verify = CreateContext();
        Assert.Equal(
            0,
            await verify.GameParticipants.CountAsync(
                participant => participant.GroupId == groupB.Id
                    && participant.ProfileId == profileA.Id));
    }

    [Fact]
    public async Task ConflictingOwnerRepresentationsAreRejected()
    {
        await using var db = CreateContext();
        await db.Database.MigrateAsync();

        var owner = await SeedAccountAsync(db);
        var other = await SeedAccountAsync(db);
        var group = await SeedGroupAsync(db, owner);

        db.ChangeTracker.Clear();
        var ownerMembership = await db.Memberships.SingleAsync(
            membership => membership.GroupId == group.Id
                && membership.Role == MembershipRole.Owner);
        ownerMembership.AccountId = other.Id;
        await db.SaveChangesAsync();

        db.Memberships.Add(new MembershipEntity
        {
            Id = Guid.NewGuid(),
            GroupId = group.Id,
            AccountId = owner.Id,
            Role = MembershipRole.Owner,
        });
        await Assert.ThrowsAsync<DbUpdateException>(
            () => db.SaveChangesAsync());

        db.ChangeTracker.Clear();

        ownerMembership = await db.Memberships.SingleAsync(
            membership => membership.GroupId == group.Id
                && membership.Role == MembershipRole.Owner);
        db.Memberships.Remove(ownerMembership);
        await Assert.ThrowsAsync<DbUpdateException>(
            () => db.SaveChangesAsync());
    }

    [Fact]
    public async Task ConcurrentArchiveAndOwnerDeleteCannotOrphanActiveGroup()
    {
        await using var db = CreateContext();
        await db.Database.MigrateAsync();

        var owner = await SeedAccountAsync(db);
        var group = await SeedGroupAsync(db, owner);
        group.IsArchived = true;
        await db.SaveChangesAsync();

        await using var archiveSession = CreateContext();
        await using var deleteSession = CreateContext();
        await using var archiveTransaction =
            await archiveSession.Database.BeginTransactionAsync();
        await using var deleteTransaction =
            await deleteSession.Database.BeginTransactionAsync();

        var archivedGroup = await archiveSession.Groups.SingleAsync(
            item => item.Id == group.Id);
        archivedGroup.IsArchived = false;
        archiveSession.Groups.Update(archivedGroup);
        await archiveSession.SaveChangesAsync();

        var ownerMembership = await deleteSession.Memberships.SingleAsync(
            membership => membership.GroupId == group.Id
                && membership.Role == MembershipRole.Owner);
        deleteSession.Memberships.Remove(ownerMembership);
        await deleteSession.SaveChangesAsync();

        var deleteCommit = deleteTransaction.CommitAsync();
        await archiveTransaction.CommitAsync();
        await Assert.ThrowsAsync<PostgresException>(
            async () => await deleteCommit);
    }

    [Theory]
    [InlineData("ReadCommitted", "move-first")]
    [InlineData("ReadCommitted", "unarchive-first")]
    [InlineData("RepeatableRead", "move-first")]
    [InlineData("RepeatableRead", "unarchive-first")]
    public async Task MembershipMoveAndUnarchiveSerializeBothOrders(
        string isolationName,
        string operationOrder)
    {
        await using var db = CreateContext();
        await db.Database.MigrateAsync();

        var owner = await SeedAccountAsync(db);
        var source = await SeedGroupAsync(db, owner, "Owner source");
        var destination = await SeedGroupAsync(db, owner, "Owner destination");

        await using var setupConnection =
            new NpgsqlConnection(_testConnectionString);
        await setupConnection.OpenAsync();
        await using var setupTransaction =
            await setupConnection.BeginTransactionAsync();
        await using (var setupCommand = setupConnection.CreateCommand())
        {
            setupCommand.Transaction = setupTransaction;
            setupCommand.CommandText =
                """
                UPDATE "poker_groups"
                SET "IsArchived" = TRUE
                WHERE "Id" IN (@sourceId, @destinationId);
                DELETE FROM "memberships"
                WHERE "GroupId" = @destinationId
                  AND "Role" = 2;
                """;
            setupCommand.Parameters.AddWithValue("sourceId", source.Id);
            setupCommand.Parameters.AddWithValue("destinationId", destination.Id);
            await setupCommand.ExecuteNonQueryAsync();
        }
        await setupTransaction.CommitAsync();

        var isolation = isolationName == "RepeatableRead"
            ? IsolationLevel.RepeatableRead
            : IsolationLevel.ReadCommitted;

        await using var moveConnection =
            new NpgsqlConnection(_testConnectionString);
        await using var unarchiveConnection =
            new NpgsqlConnection(_testConnectionString);
        await moveConnection.OpenAsync();
        await unarchiveConnection.OpenAsync();
        await using var moveTransaction =
            await moveConnection.BeginTransactionAsync(isolation);
        await using var unarchiveTransaction =
            await unarchiveConnection.BeginTransactionAsync(isolation);

        await using (var moveSettings = moveConnection.CreateCommand())
        {
            moveSettings.Transaction = moveTransaction;
            moveSettings.CommandText =
                "SET LOCAL lock_timeout = '2s'; SET LOCAL statement_timeout = '5000';";
            await moveSettings.ExecuteNonQueryAsync();
        }
        await using (var unarchiveSettings = unarchiveConnection.CreateCommand())
        {
            unarchiveSettings.Transaction = unarchiveTransaction;
            unarchiveSettings.CommandText =
                "SET LOCAL lock_timeout = '2s'; SET LOCAL statement_timeout = '5000';";
            await unarchiveSettings.ExecuteNonQueryAsync();
        }

        var moveSnapshot = await ReadOwnerSnapshotAsync(
            moveConnection,
            moveTransaction,
            source.Id,
            destination.Id);
        var unarchiveSnapshot = await ReadOwnerSnapshotAsync(
            unarchiveConnection,
            unarchiveTransaction,
            source.Id,
            destination.Id);
        Assert.True(moveSnapshot.OwnerCount >= 1);
        Assert.True(unarchiveSnapshot.OwnerCount >= 1);

        Exception? moveFailure = null;
        Exception? unarchiveFailure = null;

        if (operationOrder == "move-first")
        {
            await using (var moveCommand = moveConnection.CreateCommand())
            {
                moveCommand.Transaction = moveTransaction;
                moveCommand.CommandText =
                    """
                    UPDATE "memberships"
                    SET "GroupId" = @destinationId
                    WHERE "GroupId" = @sourceId
                      AND "AccountId" = @ownerId
                      AND "Role" = 2;
                    """;
                moveCommand.Parameters.AddWithValue("destinationId", destination.Id);
                moveCommand.Parameters.AddWithValue("sourceId", source.Id);
                moveCommand.Parameters.AddWithValue("ownerId", owner.Id);
                await moveCommand.ExecuteNonQueryAsync();
            }
            await moveTransaction.CommitAsync();

            await using (var unarchiveCommand =
                unarchiveConnection.CreateCommand())
            {
                unarchiveCommand.Transaction = unarchiveTransaction;
                unarchiveCommand.CommandText =
                    """
                    UPDATE "poker_groups"
                    SET "IsArchived" = FALSE,
                        "OwnerVersion" = "OwnerVersion" + 1
                    WHERE "Id" = @sourceId
                      AND "OwnerVersion" = @snapshotVersion;
                    """;
                unarchiveCommand.Parameters.AddWithValue("sourceId", source.Id);
                unarchiveCommand.Parameters.AddWithValue(
                    "snapshotVersion",
                    unarchiveSnapshot.SourceVersion);
                try
                {
                    Assert.Equal(0, await unarchiveCommand.ExecuteNonQueryAsync());
                }
                catch (PostgresException exception)
                {
                    Assert.True(
                        exception.SqlState == "40001"
                        || exception.SqlState == "P0001");
                }
            }
            try
            {
                await unarchiveTransaction.CommitAsync();
            }
            catch (PostgresException)
            {
            }
        }
        else
        {
            await using (var unarchiveCommand =
                unarchiveConnection.CreateCommand())
            {
                unarchiveCommand.Transaction = unarchiveTransaction;
                unarchiveCommand.CommandText =
                    """
                    UPDATE "poker_groups"
                    SET "IsArchived" = FALSE
                    WHERE "Id" = @sourceId
                      AND "OwnerVersion" = @snapshotVersion;
                    """;
                unarchiveCommand.Parameters.AddWithValue("sourceId", source.Id);
                unarchiveCommand.Parameters.AddWithValue(
                    "snapshotVersion",
                    unarchiveSnapshot.SourceVersion);
                await unarchiveCommand.ExecuteNonQueryAsync();
            }
            await unarchiveTransaction.CommitAsync();

            await using (var moveCommand = moveConnection.CreateCommand())
            {
                moveCommand.Transaction = moveTransaction;
                moveCommand.CommandText =
                    """
                    UPDATE "memberships"
                    SET "GroupId" = @destinationId
                    WHERE "GroupId" = @sourceId
                      AND "AccountId" = @ownerId
                      AND "Role" = 2;
                    """;
                moveCommand.Parameters.AddWithValue("destinationId", destination.Id);
                moveCommand.Parameters.AddWithValue("sourceId", source.Id);
                moveCommand.Parameters.AddWithValue("ownerId", owner.Id);
                await moveCommand.ExecuteNonQueryAsync();
            }
            try
            {
                await moveTransaction.CommitAsync();
            }
            catch (PostgresException exception)
            {
                Assert.True(
                    exception.SqlState == "P0001"
                    || exception.SqlState == "40001");
            }
        }

        await using var verify = CreateContext();
        var sourceOwnerCount = await verify.Memberships.CountAsync(
            membership =>
                membership.GroupId == source.Id
                && membership.Role == MembershipRole.Owner);
        var destinationOwnerCount = await verify.Memberships.CountAsync(
            membership =>
                membership.GroupId == destination.Id
                && membership.Role == MembershipRole.Owner);
        var sourceArchived = await verify.Groups
            .Where(item => item.Id == source.Id)
            .Select(item => item.IsArchived)
            .SingleAsync();

        Assert.True(
            (!sourceArchived && sourceOwnerCount == 1
                && destinationOwnerCount == 0)
            || (sourceArchived && sourceOwnerCount == 0
                && destinationOwnerCount == 1),
            $"Invalid move/unarchive state under {isolationName}/{operationOrder}");

        AssertNoUnexpectedOwnershipFailure(moveFailure);
        AssertNoUnexpectedOwnershipFailure(unarchiveFailure);
    }

    [Theory]
    [InlineData("ReadCommitted", "archive-first")]
    [InlineData("ReadCommitted", "delete-first")]
    [InlineData("RepeatableRead", "archive-first")]
    [InlineData("RepeatableRead", "delete-first")]
    public async Task SharedOwnerVersionSerializesBothTransactionOrders(
        string isolationName,
        string operationOrder)
    {
        await using var db = CreateContext();
        await db.Database.MigrateAsync();

        var owner = await SeedAccountAsync(db);
        var group = await SeedGroupAsync(db, owner);
        group.IsArchived = true;
        await db.SaveChangesAsync();

        await using var firstConnection =
            new NpgsqlConnection(_testConnectionString);
        await using var secondConnection =
            new NpgsqlConnection(_testConnectionString);
        await firstConnection.OpenAsync();
        await secondConnection.OpenAsync();

        var isolation = isolationName == "RepeatableRead"
            ? IsolationLevel.RepeatableRead
            : IsolationLevel.ReadCommitted;
        await using var firstTransaction =
            await firstConnection.BeginTransactionAsync(isolation);
        await using var secondTransaction =
            await secondConnection.BeginTransactionAsync(isolation);

        await using (var firstSettings = firstConnection.CreateCommand())
        {
            firstSettings.Transaction = firstTransaction;
            firstSettings.CommandText =
                "SET LOCAL lock_timeout = '2s'; SET LOCAL statement_timeout = '5000';";
            await firstSettings.ExecuteNonQueryAsync();
        }
        await using (var secondSettings = secondConnection.CreateCommand())
        {
            secondSettings.Transaction = secondTransaction;
            secondSettings.CommandText =
                "SET LOCAL lock_timeout = '2s'; SET LOCAL statement_timeout = '5000';";
            await secondSettings.ExecuteNonQueryAsync();
        }

        Exception? firstFailure = null;
        Exception? secondFailure = null;

        async Task ExecuteArchiveAsync(
            NpgsqlConnection connection,
            NpgsqlTransaction transaction)
        {
            await using var command = connection.CreateCommand();
            command.Transaction = transaction;
            command.CommandText =
                """
                UPDATE "poker_groups"
                SET "IsArchived" = FALSE
                WHERE "Id" = @groupId;
                """;
            command.Parameters.AddWithValue("groupId", group.Id);
            await command.ExecuteNonQueryAsync();
        }

        async Task ExecuteDeleteAsync(
            NpgsqlConnection connection,
            NpgsqlTransaction transaction)
        {
            await using var command = connection.CreateCommand();
            command.Transaction = transaction;
            command.CommandText =
                """
                DELETE FROM "memberships"
                WHERE "GroupId" = @groupId
                  AND "AccountId" = @accountId
                  AND "Role" = 2;
                """;
            command.Parameters.AddWithValue("groupId", group.Id);
            command.Parameters.AddWithValue("accountId", owner.Id);
            await command.ExecuteNonQueryAsync();
        }

        if (operationOrder == "archive-first")
        {
            await ExecuteArchiveAsync(firstConnection, firstTransaction);
            var deleteTask = ExecuteDeleteAsync(secondConnection, secondTransaction);

            try
            {
                await firstTransaction.CommitAsync();
            }
            catch (Exception exception)
            {
                firstFailure = exception;
            }

            try
            {
                await deleteTask;
                await secondTransaction.CommitAsync();
            }
            catch (Exception exception)
            {
                secondFailure = exception;
            }
        }
        else
        {
            await ExecuteDeleteAsync(firstConnection, firstTransaction);
            var archiveTask = ExecuteArchiveAsync(secondConnection, secondTransaction);

            try
            {
                await firstTransaction.CommitAsync();
            }
            catch (Exception exception)
            {
                firstFailure = exception;
            }

            try
            {
                await archiveTask;
                await secondTransaction.CommitAsync();
            }
            catch (Exception exception)
            {
                secondFailure = exception;
            }
        }

        await using var verify = CreateContext();
        var finalOwnerCount = await verify.Memberships.CountAsync(
            membership =>
                membership.GroupId == group.Id
                && membership.Role == MembershipRole.Owner);
        var finalArchived = await verify.Groups
            .Where(item => item.Id == group.Id)
            .Select(item => item.IsArchived)
            .SingleAsync();

        Assert.True(
            (finalArchived && finalOwnerCount == 0)
            || (!finalArchived && finalOwnerCount == 1),
            $"Orphaned active group under {isolationName}/{operationOrder}");

        var failures = new[] { firstFailure, secondFailure }
            .Where(failure => failure is not null)
            .Cast<Exception>()
            .ToArray();
        Assert.All(failures, failure =>
        {
            var postgres = failure as PostgresException;
            Assert.True(
                postgres is not null
                    && (postgres.SqlState == "P0001"
                        || postgres.SqlState == "40001"
                        || postgres.SqlState == "40P01"
                        || postgres.SqlState == "55P03"
                        || postgres.SqlState == "57014"),
                $"Unexpected ownership failure: {failure}");
        });
    }

    [Fact]
    public async Task MonetaryScaleAndMinorUnitsAreExact()
    {
        await using var db = CreateContext();
        await db.Database.MigrateAsync();
        var account = await SeedAccountAsync(db);
        var group = await SeedGroupAsync(db, account);

        db.Games.Add(new GameEntity
        {
            Id = Guid.NewGuid(),
            GroupId = group.Id,
            CurrencyCode = "USD",
            TimeZoneId = "UTC",
            State = GameState.Active,
            BuyInAmount = 10.009m,
            PointsPerBuyIn = 200,
            StartedAt = DateTimeOffset.UtcNow,
        });
        await Assert.ThrowsAsync<InvalidOperationException>(
            () => db.SaveChangesAsync());
    }

    [Fact]
    public async Task DirectSqlRejectsOverprecisionAndFractionalMinorUnits()
    {
        await using var db = CreateContext();
        await db.Database.MigrateAsync();

        var account = await SeedAccountAsync(db);
        var group = await SeedGroupAsync(db, account);
        var profile = new ProfileEntity
        {
            Id = Guid.NewGuid(),
            GroupId = group.Id,
            AccountId = account.Id,
            DisplayName = "Direct SQL Player",
        };
        var game = new GameEntity
        {
            Id = Guid.NewGuid(),
            GroupId = group.Id,
            CurrencyCode = "USD",
            TimeZoneId = "UTC",
            State = GameState.Active,
            BuyInAmount = 10m,
            PointsPerBuyIn = 200,
            StartedAt = DateTimeOffset.UtcNow,
        };
        db.AddRange(profile, game);
        await db.SaveChangesAsync();
        var participant = new GameParticipantEntity
        {
            Id = Guid.NewGuid(),
            GameId = game.Id,
            ProfileId = profile.Id,
            GroupId = group.Id,
            JoinOrder = 1,
            IsHost = true,
        };
        db.GameParticipants.Add(participant);
        await db.SaveChangesAsync();

        await using var connection = new NpgsqlConnection(_testConnectionString);
        await connection.OpenAsync();
        await using (var overprecision = connection.CreateCommand())
        {
            overprecision.CommandText =
                """
                INSERT INTO "games"
                  ("Id","GroupId","CurrencyCode","TimeZoneId","State",
                   "BuyInAmount","PointsPerBuyIn","StartedAt","RowVersion")
                VALUES
                  (@gameId,@groupId,'USD','UTC',0,10.009,200,@now,1);
                """;
            overprecision.Parameters.AddWithValue("gameId", Guid.NewGuid());
            overprecision.Parameters.AddWithValue("groupId", group.Id);
            overprecision.Parameters.AddWithValue("now", DateTimeOffset.UtcNow);
            var overprecisionError = await Assert.ThrowsAsync<PostgresException>(
                () => overprecision.ExecuteNonQueryAsync());
            Assert.Equal("23514", overprecisionError.SqlState);
            Assert.Equal(
                "CK_games_buy_in",
                overprecisionError.ConstraintName);
        }

        await using (var fractionalMinor = connection.CreateCommand())
        {
            fractionalMinor.CommandText =
                """
                INSERT INTO "financial_entries"
                  ("Id","GameId","ParticipantId","EntryType","MinorUnitAmount",
                   "PointQuantity","IdempotencyKey","CorrelationId",
                   "ActorAccountId","RecordedAt")
                VALUES
                  (@entryId,@gameId,@participantId,0,0.51,200,'fractional',
                   'direct-sql',@accountId,@now);
                """;
            fractionalMinor.Parameters.AddWithValue("entryId", Guid.NewGuid());
            fractionalMinor.Parameters.AddWithValue("gameId", game.Id);
            fractionalMinor.Parameters.AddWithValue("participantId", participant.Id);
            fractionalMinor.Parameters.AddWithValue("accountId", account.Id);
            fractionalMinor.Parameters.AddWithValue("now", DateTimeOffset.UtcNow);
            var fractionalError = await Assert.ThrowsAsync<PostgresException>(
                () => fractionalMinor.ExecuteNonQueryAsync());
            Assert.Equal("23514", fractionalError.SqlState);
            Assert.Equal(
                "CK_financial_entries_minor_unit_amount",
                fractionalError.ConstraintName);
        }

        await using (var validMinor = connection.CreateCommand())
        {
            validMinor.CommandText =
                """
                INSERT INTO "financial_entries"
                  ("Id","GameId","ParticipantId","EntryType","MinorUnitAmount",
                   "PointQuantity","IdempotencyKey","CorrelationId",
                   "ActorAccountId","RecordedAt")
                VALUES
                  (@entryId,@gameId,@participantId,0,100,200,'whole-minor',
                   'direct-sql-control',@accountId,@now);
                """;
            validMinor.Parameters.AddWithValue("entryId", Guid.NewGuid());
            validMinor.Parameters.AddWithValue("gameId", game.Id);
            validMinor.Parameters.AddWithValue("participantId", participant.Id);
            validMinor.Parameters.AddWithValue("accountId", account.Id);
            validMinor.Parameters.AddWithValue("now", DateTimeOffset.UtcNow);
            await validMinor.ExecuteNonQueryAsync();
        }
    }

    [Fact]
    public async Task ConsecutiveOwnerMovesReloadOwnerVersionsInSameContext()
    {
        await using var db = CreateContext();
        await db.Database.MigrateAsync();

        var owner = await SeedAccountAsync(db);
        var source = await SeedGroupAsync(db, owner, "Version source");
        var destination = await SeedGroupAsync(db, owner, "Version destination");

        await using var setupConnection =
            new NpgsqlConnection(_testConnectionString);
        await setupConnection.OpenAsync();
        await using (var setupCommand = setupConnection.CreateCommand())
        {
            setupCommand.CommandText =
                """
                UPDATE "poker_groups"
                SET "IsArchived" = TRUE
                WHERE "Id" IN (@sourceId, @destinationId);
                DELETE FROM "memberships"
                WHERE "GroupId" = @destinationId
                  AND "Role" = 2;
                """;
            setupCommand.Parameters.AddWithValue("sourceId", source.Id);
            setupCommand.Parameters.AddWithValue("destinationId", destination.Id);
            await setupCommand.ExecuteNonQueryAsync();
        }

        db.ChangeTracker.Clear();
        var sourceBefore = await db.Groups.SingleAsync(group => group.Id == source.Id);
        var destinationBefore = await db.Groups.SingleAsync(
            group => group.Id == destination.Id);
        var ownership = await db.Memberships.SingleAsync(
            membership =>
                membership.GroupId == source.Id
                && membership.Role == MembershipRole.Owner);

        ownership.GroupId = destination.Id;
        await db.SaveChangesAsync();
        await db.Entry(sourceBefore).ReloadAsync();
        await db.Entry(destinationBefore).ReloadAsync();
        var sourceAfterMove = sourceBefore.OwnerVersion;
        var destinationAfterMove = destinationBefore.OwnerVersion;

        Assert.True(sourceAfterMove > 1);
        Assert.True(destinationAfterMove > 1);

        ownership = await db.Memberships.SingleAsync(
            membership =>
                membership.GroupId == destination.Id
                && membership.Role == MembershipRole.Owner);
        ownership.GroupId = source.Id;
        await db.SaveChangesAsync();
        await db.Entry(sourceBefore).ReloadAsync();
        await db.Entry(destinationBefore).ReloadAsync();

        Assert.True(sourceBefore.OwnerVersion > sourceAfterMove);
        Assert.True(destinationBefore.OwnerVersion > destinationAfterMove);
    }

    [Fact]
    public async Task StaleGroupContextFailsAfterMembershipMove()
    {
        await using var staleContext = CreateContext();
        await using var moveContext = CreateContext();
        await staleContext.Database.MigrateAsync();

        var owner = await SeedAccountAsync(moveContext);
        var source = await SeedGroupAsync(moveContext, owner, "Stale source");
        var destination = await SeedGroupAsync(
            moveContext,
            owner,
            "Stale destination");

        await using var setupConnection =
            new NpgsqlConnection(_testConnectionString);
        await setupConnection.OpenAsync();
        await using (var setupCommand = setupConnection.CreateCommand())
        {
            setupCommand.CommandText =
                """
                UPDATE "poker_groups"
                SET "IsArchived" = TRUE
                WHERE "Id" IN (@sourceId, @destinationId);
                DELETE FROM "memberships"
                WHERE "GroupId" = @destinationId
                  AND "Role" = 2;
                """;
            setupCommand.Parameters.AddWithValue("sourceId", source.Id);
            setupCommand.Parameters.AddWithValue("destinationId", destination.Id);
            await setupCommand.ExecuteNonQueryAsync();
        }

        var staleSource = await staleContext.Groups.SingleAsync(
            group => group.Id == source.Id);
        var staleDestination = await staleContext.Groups.SingleAsync(
            group => group.Id == destination.Id);

        var moveMembership = await moveContext.Memberships.SingleAsync(
            membership =>
                membership.GroupId == source.Id
                && membership.Role == MembershipRole.Owner);
        moveMembership.GroupId = destination.Id;
        await moveContext.SaveChangesAsync();

        staleSource.IsArchived = false;
        await Assert.ThrowsAsync<DbUpdateConcurrencyException>(
            () => staleContext.SaveChangesAsync());

        staleDestination.IsArchived = true;
        await staleContext.Entry(staleDestination).ReloadAsync();
    }

    [Fact]
    public async Task StaleGameContextsConflict()
    {
        await using var db1 = CreateContext();
        await using var db2 = CreateContext();
        await db1.Database.MigrateAsync();

        var account = await SeedAccountAsync(db1);
        var group = await SeedGroupAsync(db1, account);
        var game = new GameEntity
        {
            Id = Guid.NewGuid(),
            GroupId = group.Id,
            CurrencyCode = "USD",
            TimeZoneId = "UTC",
            State = GameState.Active,
            BuyInAmount = 10m,
            PointsPerBuyIn = 200,
            StartedAt = DateTimeOffset.UtcNow,
        };
        db1.Games.Add(game);
        await db1.SaveChangesAsync();

        await using var first = CreateContext();
        await using var second = CreateContext();
        var firstGame = await first.Games.SingleAsync(x => x.Id == game.Id);
        var secondGame = await second.Games.SingleAsync(x => x.Id == game.Id);
        firstGame.TimeZoneId = "America/New_York";
        secondGame.TimeZoneId = "America/Chicago";

        await first.SaveChangesAsync();
        await Assert.ThrowsAsync<DbUpdateConcurrencyException>(
            () => second.SaveChangesAsync());
    }

    [Fact]
    public async Task UnsupportedCurrencyOddRatioAndSafetyLimitsAreRejected()
    {
        await using var db = CreateContext();
        await db.Database.MigrateAsync();
        var account = await SeedAccountAsync(db);

        db.Groups.Add(new PokerGroupEntity
        {
            Id = Guid.NewGuid(),
            Name = "EUR group",
            CurrencyCode = "EUR",
            TimeZoneId = "UTC",
            IsArchived = false,
            CreatedAt = DateTimeOffset.UtcNow,
        });
        await Assert.ThrowsAsync<InvalidOperationException>(
            () => db.SaveChangesAsync());

        db.ChangeTracker.Clear();
        var group = await SeedGroupAsync(db, account);
        foreach (var (ratio, amount) in new[]
        {
            (201L, 10m),
            (1_000_001L, 10m),
            (200L, 100_000.01m),
        })
        {
            db.Games.Add(new GameEntity
            {
                Id = Guid.NewGuid(),
                GroupId = group.Id,
                CurrencyCode = "USD",
                TimeZoneId = "UTC",
                State = GameState.Active,
                BuyInAmount = amount,
                PointsPerBuyIn = ratio,
                StartedAt = DateTimeOffset.UtcNow,
            });
            await Assert.ThrowsAsync<InvalidOperationException>(
                () => db.SaveChangesAsync());
            db.ChangeTracker.Clear();
        }
    }

    [Fact]
    public async Task DuplicateIdempotencyFailureIsPostgres23505Only()
    {
        await using var db = CreateContext();
        await db.Database.MigrateAsync();
        var account = await SeedAccountAsync(db);
        var group = await SeedGroupAsync(db, account);
        var profile = new ProfileEntity
        {
            Id = Guid.NewGuid(),
            GroupId = group.Id,
            AccountId = account.Id,
            DisplayName = "Idempotency Player",
        };
        var game = new GameEntity
        {
            Id = Guid.NewGuid(),
            GroupId = group.Id,
            CurrencyCode = "USD",
            TimeZoneId = "UTC",
            State = GameState.Active,
            BuyInAmount = 10m,
            PointsPerBuyIn = 200,
            StartedAt = DateTimeOffset.UtcNow,
        };
        db.AddRange(profile, game);
        await db.SaveChangesAsync();
        var participant = new GameParticipantEntity
        {
            Id = Guid.NewGuid(),
            GameId = game.Id,
            ProfileId = profile.Id,
            GroupId = group.Id,
            JoinOrder = 1,
            IsHost = true,
        };
        db.GameParticipants.Add(participant);
        await db.SaveChangesAsync();

        async Task<Exception?> InsertAsync()
        {
            await using var concurrentDb = CreateContext();
            try
            {
                concurrentDb.FinancialEntries.Add(new FinancialEntryEntity
                {
                    Id = Guid.NewGuid(),
                    GameId = game.Id,
                    ParticipantId = participant.Id,
                    EntryType = FinancialEntryType.BuyIn,
                    MinorUnitAmount = 1000,
                    PointQuantity = 200,
                    IdempotencyKey = "exact-23505-key",
                    CorrelationId = Guid.NewGuid().ToString("N"),
                    ActorAccountId = account.Id,
                    RecordedAt = DateTimeOffset.UtcNow,
                });
                await concurrentDb.SaveChangesAsync();
                return null;
            }
            catch (Exception exception)
            {
                return exception;
            }
        }

        var exceptions = await Task.WhenAll(InsertAsync(), InsertAsync());
        var postgresExceptions = exceptions
            .OfType<DbUpdateException>()
            .Select(exception => exception.InnerException)
            .OfType<PostgresException>()
            .ToArray();

        Assert.Equal(1, postgresExceptions.Count(
            exception => exception.SqlState == "23505"
                && exception.ConstraintName
                    == "IX_financial_entries_ActorAccountId_IdempotencyKey"));
        Assert.Equal(1, exceptions.Count(exception => exception is null));
        Assert.All(exceptions.Where(exception => exception is not null),
            exception => Assert.IsAssignableFrom<DbUpdateException>(exception));
    }

    private static async Task<T> ExecuteScalarAsync<T>(
        NpgsqlConnection connection,
        string sql)
    {
        await using var command = connection.CreateCommand();
        command.CommandText = sql;
        var value = await command.ExecuteScalarAsync();
        return (T)value!;
    }

    private sealed record OwnerSnapshot(
        long SourceVersion,
        long DestinationVersion,
        long OwnerCount);

    private static async Task<OwnerSnapshot> ReadOwnerSnapshotAsync(
        NpgsqlConnection connection,
        NpgsqlTransaction transaction,
        Guid sourceGroupId,
        Guid destinationGroupId)
    {
        await using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText =
            """
            SELECT
                (SELECT "OwnerVersion" FROM "poker_groups" WHERE "Id" = @sourceId),
                (SELECT "OwnerVersion" FROM "poker_groups" WHERE "Id" = @destinationId),
                (SELECT COUNT(*) FROM "memberships"
                 WHERE "GroupId" = @sourceId
                   AND "Role" = 2);
            """;
        command.Parameters.AddWithValue("sourceId", sourceGroupId);
        command.Parameters.AddWithValue("destinationId", destinationGroupId);
        await using var reader = await command.ExecuteReaderAsync();
        await reader.ReadAsync();
        return new OwnerSnapshot(
            reader.GetInt64(0),
            reader.GetInt64(1),
            reader.GetInt64(2));
    }

    private static void AssertNoUnexpectedOwnershipFailure(Exception? failure)
    {
        if (failure is null)
        {
            return;
        }

        var postgres = failure as PostgresException;
        Assert.True(
            postgres is not null
                && (postgres.SqlState == "P0001"
                    || postgres.SqlState == "40001"
                    || postgres.SqlState == "40P01"
                    || postgres.SqlState == "55P03"
                    || postgres.SqlState == "57014"),
            $"Unexpected ownership failure: {failure}");
    }

    private PokerDbContext CreateContext()
    {
        var options = new DbContextOptionsBuilder<PokerDbContext>()
            .UseNpgsql(_testConnectionString)
            .Options;
        return new PokerDbContext(options);
    }

    private static async Task<UserAccountEntity> SeedAccountAsync(PokerDbContext db)
    {
        var account = new UserAccountEntity
        {
            Id = Guid.NewGuid(),
            Issuer = "synthetic",
            Subject = Guid.NewGuid().ToString("N"),
        };
        db.UserAccounts.Add(account);
        await db.SaveChangesAsync();
        return account;
    }

    private static async Task<PokerGroupEntity> SeedGroupAsync(
        PokerDbContext db,
        UserAccountEntity account,
        string name = "Synthetic group")
    {
        var group = new PokerGroupEntity
        {
            Id = Guid.NewGuid(),
            Name = name,
            CurrencyCode = "USD",
            TimeZoneId = "UTC",
            IsArchived = false,
            CreatedAt = DateTimeOffset.UtcNow,
        };
        db.Groups.Add(group);
        db.Memberships.Add(new MembershipEntity
        {
            Id = Guid.NewGuid(),
            GroupId = group.Id,
            AccountId = account.Id,
            Role = MembershipRole.Owner,
        });
        await db.SaveChangesAsync();
        await db.Entry(group).ReloadAsync();
        return group;
    }

    private static async Task<string[]> AppliedTableNamesAsync(PokerDbContext db)
    {
        await using var connection = new NpgsqlConnection(
            db.Database.GetConnectionString());
        await connection.OpenAsync();
        await using var command = connection.CreateCommand();
        command.CommandText =
            "SELECT table_name FROM information_schema.tables "
            + "WHERE table_schema = 'public'";
        await using var reader = await command.ExecuteReaderAsync();
        var names = new List<string>();
        while (await reader.ReadAsync())
        {
            var name = reader.GetString(0);
            if (name != "__EFMigrationsHistory")
            {
                names.Add(name);
            }
        }
        return names.ToArray();
    }
}
