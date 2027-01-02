using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Npgsql;
using Poker.Application.Authorization;
using Poker.Application.Financial;
using Poker.Domain.Authorization;
using Poker.Domain.Financial;
using Poker.Infrastructure.Persistence;
using Poker.Infrastructure.Persistence.Entities;
using System.Text.Json;

namespace Poker.Api.IntegrationTests;

public sealed class FinancialCommandTransactionTests : IAsyncLifetime
{
    private readonly string _databaseName =
        $"poker_ai_txn01_{Guid.NewGuid():N}";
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
            command.CommandText = $"CREATE DATABASE \"{_databaseName}\"";
            await command.ExecuteNonQueryAsync();
        }

        var builder = new NpgsqlConnectionStringBuilder(_adminConnectionString)
        {
            Database = _databaseName,
        };
        _testConnectionString = builder.ConnectionString;

        await using var db = CreateContext();
        await db.Database.MigrateAsync();
    }

    public async Task DisposeAsync()
    {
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
    public async Task OversizedNonAutoResultStillRollsBack()
    {
        await using var setup = CreateContext();
        var actor = await SeedAccountAsync(setup);
        var group = await SeedGroupAsync(setup, actor);
        var (game, _) = await SeedGameAsync(setup, group, actor);
        var scope = Scope(actor, group, game);
        await using var commandDb = CreateContext();
        var error = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            new FinancialCommandTransaction(commandDb).ExecuteAsync(
                scope, new SyntheticRequest("oversized", 1),
                (_, _) => Task.FromResult(true),
                (_, _, _) => Task.FromResult(new string('x', 32768)),
                CancellationToken.None));

        Assert.Contains("exceeds the storage limit", error.Message);
        setup.ChangeTracker.Clear();
        Assert.Equal(game.RowVersion, (await setup.Games.SingleAsync()).RowVersion);
        Assert.Empty(await setup.FinancialCommands.ToArrayAsync());
        Assert.Empty(await setup.AuditEvents.ToArrayAsync());
        Assert.Empty(await setup.RealtimeOutbox.ToArrayAsync());
    }

    [Fact]
    public async Task RaceAtSameVersionCommitsOnlyOneDistinctChildEntry()
    {
        await using var setup = CreateContext();
        var actor = await SeedAccountAsync(setup);
        var group = await SeedGroupAsync(setup, actor);
        var (game, participant) = await SeedGameAsync(setup, group, actor);

        var scope = Scope(actor, group, game);
        var firstRequest = new SyntheticRequest("race-first", 125);
        var secondRequest = new SyntheticRequest("race-second", 126);
        await using var firstDb = CreateContext();
        await using var secondDb = CreateContext();
        var first = new FinancialCommandTransaction(firstDb);
        var second = new FinancialCommandTransaction(secondDb);

        var firstTask = first.ExecuteAsync(
            scope with { IdempotencyKey = scope.IdempotencyKey + "-second" },
            firstRequest,
            (_, _) => Task.FromResult(true),
            (accountId, version, cancellationToken) =>
                AddEntryAsync(firstDb, actor.Id, group.Id, game.Id, participant.Id,
                    accountId, version, "race-first", firstRequest, cancellationToken),
            CancellationToken.None);
        var secondTask = second.ExecuteAsync(
            scope,
            secondRequest,
            (_, _) => Task.FromResult(true),
            (accountId, version, cancellationToken) =>
                AddEntryAsync(secondDb, actor.Id, group.Id, game.Id, participant.Id,
                    accountId, version, "race-second", secondRequest, cancellationToken),
            CancellationToken.None);

        var results = await Task.WhenAll(firstTask, secondTask);

        Assert.Contains(results, result => result.Status == FinancialCommandStatus.Succeeded);
        Assert.Contains(results, result => result.Status == FinancialCommandStatus.Conflict);
        Assert.Equal(1, await setup.FinancialEntries.CountAsync(
            entry => entry.GameId == game.Id));
        Assert.Equal(1, await setup.FinancialCommands.CountAsync(
            command => command.GameId == game.Id));
        Assert.Equal(1, await setup.AuditEvents.CountAsync(
            audit => audit.TargetGroupId == group.Id));
        Assert.Equal(1, await setup.RealtimeOutbox.CountAsync(
            item => item.GroupId == group.Id));
        var audit = await setup.AuditEvents.SingleAsync();
        var notification = await setup.RealtimeOutbox.SingleAsync();
        Assert.Equal(scope.ExpectedVersion + 1, audit.ResourceVersion);
        Assert.Equal(scope.ExpectedVersion + 1, notification.ResourceVersion);
        Assert.Equal(game.Id, notification.ResourceId);

        setup.ChangeTracker.Clear();
        Assert.Equal(game.RowVersion + 1, (await setup.Games.SingleAsync(
            item => item.Id == game.Id)).RowVersion);
        Assert.Single(await setup.FinancialEntries
            .Where(entry => entry.GameId == game.Id)
            .ToArrayAsync());
    }

    [Fact]
    public async Task ExpenseWithoutPayerContributorRollsBackTheFinancialCommand()
    {
        await using var setup = CreateContext();
        var actor = await SeedAccountAsync(setup);
        var group = await SeedGroupAsync(setup, actor);
        var (game, participant) = await SeedGameAsync(setup, group, actor);
        var scope = Scope(actor, group, game) with { Operation = GroupOperation.ManageExpenses };
        await using var commandDb = CreateContext();

        var error = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            new FinancialCommandTransaction(commandDb).ExecuteAsync(
                scope,
                new SyntheticRequest("missing-expense-payer", 100),
                (_, _) => Task.FromResult(true),
                (accountId, _, _) =>
                {
                    var entry = new FinancialEntryEntity
                    {
                        Id = Guid.NewGuid(),
                        GameId = game.Id,
                        ParticipantId = participant.Id,
                        EntryType = FinancialEntryType.Expense,
                        MinorUnitAmount = 100,
                        ExpenseDescription = "Synthetic expense",
                        ActorAccountId = accountId,
                        CorrelationId = scope.CorrelationId,
                        RecordedAt = DateTimeOffset.UtcNow,
                    };
                    commandDb.FinancialEntries.Add(entry);
                    return Task.FromResult(new SyntheticResult(entry.Id, "invalid"));
                },
                CancellationToken.None));

        Assert.Contains("payer exactly once", error.Message);
        setup.ChangeTracker.Clear();
        Assert.Equal(game.RowVersion, (await setup.Games.SingleAsync()).RowVersion);
        Assert.Empty(await setup.FinancialEntries.ToArrayAsync());
        Assert.Empty(await setup.ExpenseContributors.ToArrayAsync());
        Assert.Empty(await setup.FinancialCommands.ToArrayAsync());
        Assert.Empty(await setup.AuditEvents.ToArrayAsync());
        Assert.Empty(await setup.RealtimeOutbox.ToArrayAsync());
    }

    [Fact]
    public async Task IdenticalLostResponseReplayReturnsStoredResultAndChangedPayloadConflicts()
    {
        await using var setup = CreateContext();
        var actor = await SeedAccountAsync(setup);
        var group = await SeedGroupAsync(setup, actor);
        var (game, participant) = await SeedGameAsync(setup, group, actor);
        var scope = Scope(actor, group, game);
        var originalRequest = new SyntheticRequest("buy-in-original", 100);

        SyntheticResult? originalResult;
        await using (var firstDb = CreateContext())
        {
            var first = new FinancialCommandTransaction(firstDb);
            var applyCount = 0;
            var result = await first.ExecuteAsync(
                scope,
                originalRequest,
                (_, _) => Task.FromResult(true),
                async (accountId, version, cancellationToken) =>
                {
                    applyCount++;
                    return await AddEntryAsync(firstDb, actor.Id, group.Id, game.Id,
                        participant.Id, accountId, version, "lost-response",
                        originalRequest, cancellationToken);
                },
                CancellationToken.None);

            Assert.Equal(FinancialCommandStatus.Succeeded, result.Status);
            Assert.Equal(1, applyCount);
            originalResult = result.Value;
        }

        await using (var replayDb = CreateContext())
        {
            var replay = new FinancialCommandTransaction(replayDb);
            var applyCount = 0;
            var replayResult = await replay.ExecuteAsync<SyntheticRequest, SyntheticResult>(
                scope,
                originalRequest,
                (_, _) => Task.FromResult(true),
                (_, _, _) =>
                {
                    applyCount++;
                    throw new InvalidOperationException("Stored replay must not invoke apply.");
                },
                CancellationToken.None);

            Assert.Equal(FinancialCommandStatus.Succeeded, replayResult.Status);
            Assert.Equal(0, applyCount);
            Assert.Equal(originalResult, replayResult.Value);
        }

        await using var changedDb = CreateContext();
        var changed = new FinancialCommandTransaction(changedDb);
        var changedApplyCount = 0;
        var changedResult = await changed.ExecuteAsync(
            scope,
            new SyntheticRequest("changed-payload", 999),
            (_, _) => Task.FromResult(true),
            (_, _, _) =>
            {
                changedApplyCount++;
                return Task.FromResult(new SyntheticResult(Guid.Empty, "changed"));
            },
            CancellationToken.None);

        Assert.Equal(FinancialCommandStatus.Conflict, changedResult.Status);
        Assert.Equal(0, changedApplyCount);
        Assert.Equal(1, await setup.FinancialEntries.CountAsync(
            entry => entry.GameId == game.Id));
        Assert.Equal(1, await setup.FinancialCommands.CountAsync(
            command => command.GameId == game.Id));
        Assert.Equal(1, await setup.AuditEvents.CountAsync(
            audit => audit.TargetGroupId == group.Id));
        Assert.Equal(1, await setup.RealtimeOutbox.CountAsync(
            item => item.GroupId == group.Id));
    }

    [Fact]
    public async Task ConcurrentIdenticalCommandsReturnOneStoredResult()
    {
        await using var setup = CreateContext();
        var actor = await SeedAccountAsync(setup);
        var group = await SeedGroupAsync(setup, actor);
        var (game, participant) = await SeedGameAsync(setup, group, actor);
        var scope = Scope(actor, group, game);
        var request = new SyntheticRequest("same-command", 100);
        var applyCount = 0;
        await using var firstDb = CreateContext();
        await using var secondDb = CreateContext();

        Task<FinancialCommandResult<SyntheticResult>> RunAsync(PokerDbContext db) =>
            new FinancialCommandTransaction(db).ExecuteAsync<SyntheticRequest, SyntheticResult>(
                scope, request, (_, _) => Task.FromResult(true),
                (accountId, version, cancellationToken) =>
                {
                    Interlocked.Increment(ref applyCount);
                    return AddEntryAsync(db, actor.Id, group.Id, game.Id,
                        participant.Id, accountId, version, "same-command", request, cancellationToken);
                }, CancellationToken.None);

        var results = await Task.WhenAll(RunAsync(firstDb), RunAsync(secondDb));
        Assert.All(results, result => Assert.Equal(FinancialCommandStatus.Succeeded, result.Status));
        Assert.Equal(results[0].Value, results[1].Value);
        Assert.Equal(1, applyCount);
        Assert.Equal(1, await setup.FinancialEntries.CountAsync());
        Assert.Equal(1, await setup.FinancialCommands.CountAsync());
        Assert.Equal(1, await setup.RealtimeOutbox.CountAsync());
    }

    [Fact]
    public async Task RetryReauthorizesResourceAndRevokedMembershipAndDeniesCrossGroup()
    {
        await using var setup = CreateContext();
        var owner = await SeedAccountAsync(setup);
        var actor = await SeedAccountAsync(setup);
        var foreignOwner = await SeedAccountAsync(setup);
        var group = await SeedGroupAsync(setup, owner);
        setup.Memberships.Add(new MembershipEntity
        {
            Id = Guid.NewGuid(),
            GroupId = group.Id,
            AccountId = actor.Id,
            Role = GroupRole.Organizer,
        });
        await setup.SaveChangesAsync();
        var otherGroup = await SeedGroupAsync(setup, foreignOwner, "Other synthetic group");
        var (game, participant) = await SeedGameAsync(setup, group, actor);
        var (otherGame, _) = await SeedGameAsync(setup, otherGroup, foreignOwner);
        var request = new SyntheticRequest("revoked-retry", 50);
        var scope = Scope(actor, group, game);

        await using var firstDb = CreateContext();
        var first = new FinancialCommandTransaction(firstDb);
        var succeeded = await first.ExecuteAsync(
            scope,
            request,
            (_, _) => Task.FromResult(true),
            (accountId, version, cancellationToken) =>
                AddEntryAsync(firstDb, actor.Id, group.Id, game.Id, participant.Id,
                    accountId, version, "revoked-retry", request, cancellationToken),
            CancellationToken.None);
        Assert.Equal(FinancialCommandStatus.Succeeded, succeeded.Status);

        await using var revokedDb = CreateContext();
        var revoked = new FinancialCommandTransaction(revokedDb);
        var applyCount = 0;
        var retry = await revoked.ExecuteAsync(
            scope,
            request,
            (_, _) => Task.FromResult(false),
            (_, _, _) =>
            {
                applyCount++;
                return Task.FromResult(new SyntheticResult(Guid.Empty, "must-not-run"));
            },
            CancellationToken.None);

        Assert.Equal(FinancialCommandStatus.Forbidden, retry.Status);
        Assert.Equal(0, applyCount);

        var membership = await setup.Memberships.SingleAsync(
            item => item.GroupId == group.Id && item.AccountId == actor.Id);
        membership.RevokedAt = DateTimeOffset.UtcNow;
        await setup.SaveChangesAsync();
        await using var membershipDb = CreateContext();
        var membershipRetry = await new FinancialCommandTransaction(membershipDb)
            .ExecuteAsync<SyntheticRequest, SyntheticResult>(
                scope, request, (_, _) => Task.FromResult(true),
                (_, _, _) => throw new InvalidOperationException("Revoked retry must not run."),
                CancellationToken.None);
        Assert.Equal(FinancialCommandStatus.NotFound, membershipRetry.Status);

        await using var crossGroupDb = CreateContext();
        var crossGroup = new FinancialCommandTransaction(crossGroupDb);
        var crossApplyCount = 0;
        var denied = await crossGroup.ExecuteAsync(
            Scope(actor, otherGroup, otherGame),
            new SyntheticRequest("cross-group", 75),
            (_, _) => Task.FromResult(false),
            (_, _, _) =>
            {
                crossApplyCount++;
                return Task.FromResult(new SyntheticResult(Guid.Empty, "must-not-run"));
            },
            CancellationToken.None);

        Assert.Equal(FinancialCommandStatus.NotFound, denied.Status);
        Assert.Equal(0, crossApplyCount);
    }

    [Fact]
    public async Task MissingGameReturnsNotFoundWithoutWrites()
    {
        await using var setup = CreateContext();
        var actor = await SeedAccountAsync(setup);
        var group = await SeedGroupAsync(setup, actor);
        var missingGameId = Guid.NewGuid();
        var missingScope = new FinancialCommandScope(
            new ActorIdentity(actor.Issuer, actor.Subject),
            group.Id,
            missingGameId,
            GroupOperation.RecordBuyInsAndReturns,
            "synthetic-buy-in",
            "missing-game-" + Guid.NewGuid().ToString("N"),
            1,
            "missing-game-correlation");

        await using var db = CreateContext();
        var transaction = new FinancialCommandTransaction(db);
        var applyCount = 0;
        var result = await transaction.ExecuteAsync(
            missingScope,
            new SyntheticRequest("missing", 10),
            (_, _) => Task.FromResult(true),
            (_, _, _) =>
            {
                applyCount++;
                return Task.FromResult(new SyntheticResult(Guid.Empty, "must-not-run"));
            },
            CancellationToken.None);

        Assert.Equal(FinancialCommandStatus.NotFound, result.Status);
        Assert.Equal(0, applyCount);
        Assert.Equal(0, await db.FinancialEntries.CountAsync());
        Assert.Equal(0, await db.FinancialCommands.CountAsync());
        Assert.Equal(0, await db.AuditEvents.CountAsync());
        Assert.Equal(0, await db.RealtimeOutbox.CountAsync());
    }

    [Theory]
    [InlineData(GameState.Archived)]
    [InlineData(GameState.Finalized)]
    public async Task NewCommandCannotWriteToNonActiveGame(GameState state)
    {
        await using var setup = CreateContext();
        var actor = await SeedAccountAsync(setup);
        var group = await SeedGroupAsync(setup, actor);
        var (game, participant) = await SeedGameAsync(setup, group, actor);
        game.State = state;
        game.ArchivedFromState = state == GameState.Archived ? GameState.Active : null;
        await setup.SaveChangesAsync();
        var scope = Scope(actor, group, game);
        var initialGroupVersion = group.RealtimeVersion;
        var applyCount = 0;
        var request = new SyntheticRequest("non-active", 100);

        await using var db = CreateContext();
        var result = await new FinancialCommandTransaction(db).ExecuteAsync(
            scope, request, (_, _) => Task.FromResult(true),
            (accountId, version, cancellationToken) =>
            {
                applyCount++;
                return AddEntryAsync(db, actor.Id, group.Id, game.Id,
                    participant.Id, accountId, version, "non-active", request, cancellationToken);
            }, CancellationToken.None);

        Assert.Equal(FinancialCommandStatus.Conflict, result.Status);
        Assert.Equal(0, applyCount);
        setup.ChangeTracker.Clear();
        Assert.Equal(scope.ExpectedVersion, (await setup.Games.SingleAsync()).RowVersion);
        Assert.Equal(initialGroupVersion, (await setup.Groups.SingleAsync()).RealtimeVersion);
        Assert.Empty(await setup.FinancialEntries.ToArrayAsync());
        Assert.Empty(await setup.FinancialCommands.ToArrayAsync());
        Assert.Empty(await setup.AuditEvents.ToArrayAsync());
        Assert.Empty(await setup.RealtimeOutbox.ToArrayAsync());
    }

    [Fact]
    public async Task AuthorizedRetryAfterArchivalReturnsStoredResultWithoutNewWrites()
    {
        await using var setup = CreateContext();
        var actor = await SeedAccountAsync(setup);
        var group = await SeedGroupAsync(setup, actor);
        var (game, participant) = await SeedGameAsync(setup, group, actor);
        var scope = Scope(actor, group, game);
        var request = new SyntheticRequest("before-archive", 100);
        await using var firstDb = CreateContext();
        var first = await new FinancialCommandTransaction(firstDb).ExecuteAsync(
            scope, request, (_, _) => Task.FromResult(true),
            (accountId, version, cancellationToken) =>
                AddEntryAsync(firstDb, actor.Id, group.Id, game.Id,
                    participant.Id, accountId, version, "before-archive", request, cancellationToken),
            CancellationToken.None);
        Assert.Equal(FinancialCommandStatus.Succeeded, first.Status);

        await setup.Entry(game).ReloadAsync();
        game.State = GameState.Archived;
        game.ArchivedFromState = GameState.Active;
        await setup.SaveChangesAsync();
        var archivedVersion = game.RowVersion;
        var groupVersion = (await setup.Groups.AsNoTracking().SingleAsync()).RealtimeVersion;

        await using var retryDb = CreateContext();
        var retry = await new FinancialCommandTransaction(retryDb)
            .ExecuteAsync<SyntheticRequest, SyntheticResult>(
                scope, request, (_, _) => Task.FromResult(true),
                (_, _, _) => throw new InvalidOperationException("Replay must not execute."),
                CancellationToken.None);

        Assert.Equal(FinancialCommandStatus.Succeeded, retry.Status);
        Assert.Equal(first.Value, retry.Value);
        setup.ChangeTracker.Clear();
        Assert.Equal(archivedVersion, (await setup.Games.SingleAsync()).RowVersion);
        Assert.Equal(groupVersion, (await setup.Groups.SingleAsync()).RealtimeVersion);
        Assert.Equal(1, await setup.FinancialEntries.CountAsync());
        Assert.Equal(1, await setup.FinancialCommands.CountAsync());
        Assert.Equal(1, await setup.AuditEvents.CountAsync());
        Assert.Equal(1, await setup.RealtimeOutbox.CountAsync());
    }

    [Fact]
    public async Task ReversalPermissionCannotCreateUnlinkedEntry()
    {
        await using var setup = CreateContext();
        var owner = await SeedAccountAsync(setup);
        var organizer = await SeedAccountAsync(setup);
        var group = await SeedGroupAsync(setup, owner);
        setup.Memberships.Add(new MembershipEntity
        {
            Id = Guid.NewGuid(),
            GroupId = group.Id,
            AccountId = organizer.Id,
            Role = GroupRole.Organizer,
            OrganizerPermissions = (long)OrganizerPermission.ReverseTransactions,
        });
        await setup.SaveChangesAsync();
        var (game, participant) = await SeedGameAsync(setup, group, organizer);
        var scope = Scope(organizer, group, game) with { Operation = GroupOperation.ReverseTransactions };
        var initialGroupVersion = group.RealtimeVersion;
        var request = new SyntheticRequest("unrelated-buy-in", 100);
        var applyCount = 0;

        await using var db = CreateContext();
        var failure = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            new FinancialCommandTransaction(db).ExecuteAsync<SyntheticRequest, SyntheticResult>(
                scope, request, (_, _) => Task.FromResult(true),
                (accountId, version, cancellationToken) =>
                {
                    applyCount++;
                    return AddEntryAsync(db, organizer.Id, group.Id, game.Id,
                        participant.Id, accountId, version, "unrelated", request, cancellationToken);
                }, CancellationToken.None));

        Assert.Contains("does not match", failure.Message);
        Assert.Equal(1, applyCount);
        setup.ChangeTracker.Clear();
        Assert.Equal(scope.ExpectedVersion, (await setup.Games.SingleAsync()).RowVersion);
        Assert.Equal(initialGroupVersion, (await setup.Groups.SingleAsync()).RealtimeVersion);
        Assert.Empty(await setup.FinancialEntries.ToArrayAsync());
        Assert.Empty(await setup.FinancialCommands.ToArrayAsync());
        Assert.Empty(await setup.AuditEvents.ToArrayAsync());
        Assert.Empty(await setup.RealtimeOutbox.ToArrayAsync());
    }

    [Fact]
    public async Task AdjustmentOnlyReversalCannotStageAnotherTransactionType()
    {
        await using var setup = CreateContext();
        var owner = await SeedAccountAsync(setup);
        var organizer = await SeedAccountAsync(setup);
        var group = await SeedGroupAsync(setup, owner);
        setup.Memberships.Add(new MembershipEntity
        {
            Id = Guid.NewGuid(),
            GroupId = group.Id,
            AccountId = organizer.Id,
            Role = GroupRole.Organizer,
            OrganizerPermissions = (long)OrganizerPermission.MakeFinancialAdjustments,
        });
        await setup.SaveChangesAsync();
        var (game, participant) = await SeedGameAsync(setup, group, owner);
        var adjustment = new FinancialEntryEntity
        {
            Id = Guid.NewGuid(),
            GameId = game.Id,
            ParticipantId = participant.Id,
            ActorAccountId = owner.Id,
            EntryType = FinancialEntryType.Adjustment,
            AdjustmentLinkage = AdjustmentLinkage.Independent,
            PointQuantity = -5,
            IdempotencyKey = "adj03-scope-adjustment",
            RecordedAt = DateTimeOffset.UtcNow,
            CorrelationId = "synthetic-adjustment",
        };
        var buyIn = new FinancialEntryEntity
        {
            Id = Guid.NewGuid(),
            GameId = game.Id,
            ParticipantId = participant.Id,
            ActorAccountId = owner.Id,
            EntryType = FinancialEntryType.BuyIn,
            PointQuantity = 200,
            IdempotencyKey = "adj03-scope-buy-in",
            RecordedAt = DateTimeOffset.UtcNow,
            CorrelationId = "synthetic-buy-in",
        };
        setup.AddRange(adjustment, buyIn);
        await setup.SaveChangesAsync();
        var scope = new FinancialCommandScope(
            new ActorIdentity(organizer.Issuer, organizer.Subject),
            group.Id, game.Id, GroupOperation.ReverseTransactions, "game.financial-reversal.v1",
            "adj03-scope-test", game.RowVersion, "adj03-scope-test");
        var request = new ReversalRequest(participant.Id, adjustment.Id, game.RowVersion, "Synthetic");

        await using var db = CreateContext();
        var result = await new FinancialCommandTransaction(db).ExecuteAsync(
            scope, request, (_, _) => Task.FromResult(true),
            (accountId, _, _) =>
            {
                var marker = new FinancialEntryEntity
                {
                    Id = Guid.NewGuid(),
                    GameId = game.Id,
                    ParticipantId = participant.Id,
                    ActorAccountId = accountId,
                    EntryType = FinancialEntryType.Reversal,
                    RecordedAt = DateTimeOffset.UtcNow,
                    CorrelationId = "adj03-scope-test",
                };
                db.FinancialEntries.Add(marker);
                db.FinancialReversals.Add(new FinancialReversalEntity
                {
                    GameId = game.Id,
                    ParticipantId = participant.Id,
                    OriginalEntryId = buyIn.Id,
                    OriginalEntryType = FinancialEntryType.BuyIn,
                    ReversalEntryId = marker.Id,
                    ReversalEntryType = FinancialEntryType.Reversal,
                    Reason = "Synthetic",
                });
                return Task.FromResult(new SyntheticResult(marker.Id, "wrong target"));
            }, CancellationToken.None);
        Assert.Equal(FinancialCommandStatus.Forbidden, result.Status);
        setup.ChangeTracker.Clear();
        Assert.Equal(game.RowVersion, (await setup.Games.SingleAsync()).RowVersion);
        Assert.Equal(2, await setup.FinancialEntries.CountAsync());
        Assert.Empty(await setup.FinancialReversals.ToArrayAsync());
        Assert.Empty(await setup.FinancialCommands.ToArrayAsync());
        Assert.Empty(await setup.AuditEvents.ToArrayAsync());
        Assert.Empty(await setup.RealtimeOutbox.ToArrayAsync());
    }

    [Fact]
    public async Task ReversalRejectsCombinedProposalProvenanceEditAndRollsBack()
    {
        await using var setup = CreateContext();
        var owner = await SeedAccountAsync(setup);
        var group = await SeedGroupAsync(setup, owner);
        var (game, participant) = await SeedGameAsync(setup, group, owner);
        var original = new FinancialEntryEntity
        {
            Id = Guid.NewGuid(),
            GameId = game.Id,
            ParticipantId = participant.Id,
            ActorAccountId = owner.Id,
            EntryType = FinancialEntryType.BuyIn,
            PointQuantity = 200,
            MinorUnitAmount = 10m,
            RecordedAt = DateTimeOffset.UtcNow,
            CorrelationId = "reversal-rollback",
        };
        var proposal = new SettlementProposalEntity
        {
            Id = Guid.NewGuid(),
            GameId = game.Id,
            SourceGameVersion = 1,
            Status = SettlementProposalStatus.Draft,
        };
        setup.AddRange(original, proposal);
        await setup.SaveChangesAsync();

        var scope = new FinancialCommandScope(
            new ActorIdentity(owner.Issuer, owner.Subject),
            group.Id,
            game.Id,
            GroupOperation.ReverseTransactions,
            "game.financial-reversal.v1",
            "reversal-combined-edit",
            game.RowVersion,
            "reversal-combined-edit");

        await using var db = CreateContext();
        var failure = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            new FinancialCommandTransaction(db).ExecuteAsync(
                scope,
                new SyntheticRequest("combined-provenance-edit", 200),
                (_, _) => Task.FromResult(true),
                (accountId, _, cancellationToken) =>
                {
                    var marker = new FinancialEntryEntity
                    {
                        Id = Guid.NewGuid(),
                        GameId = game.Id,
                        ParticipantId = participant.Id,
                        ActorAccountId = accountId,
                        EntryType = FinancialEntryType.Reversal,
                        MinorUnitAmount = 0,
                        PointQuantity = 0,
                        RecordedAt = DateTimeOffset.UtcNow,
                        CorrelationId = "reversal-combined-edit",
                    };
                    db.FinancialEntries.Add(marker);
                    db.FinancialReversals.Add(new FinancialReversalEntity
                    {
                        GameId = game.Id,
                        ParticipantId = participant.Id,
                        OriginalEntryId = original.Id,
                        OriginalEntryType = FinancialEntryType.BuyIn,
                        ReversalEntryId = marker.Id,
                        ReversalEntryType = FinancialEntryType.Reversal,
                        Reason = "Synthetic combined edit",
                    });
                    var trackedProposal = db.SettlementProposals.Single(
                        item => item.Id == proposal.Id);
                    trackedProposal.Status = SettlementProposalStatus.Cancelled;
                    trackedProposal.SourceGameVersion = 99;
                    return Task.FromResult(new SyntheticResult(marker.Id, "combined-edit"));
                },
                CancellationToken.None));

        Assert.Contains("provenance", failure.Message);
        setup.ChangeTracker.Clear();
        var storedProposal = await setup.SettlementProposals.SingleAsync(
            item => item.Id == proposal.Id);
        Assert.Equal(SettlementProposalStatus.Draft, storedProposal.Status);
        Assert.Equal(1, storedProposal.SourceGameVersion);
        Assert.Empty(await setup.FinancialReversals.ToArrayAsync());
        Assert.Single(await setup.FinancialEntries.ToArrayAsync());
        Assert.Empty(await setup.FinancialCommands.ToArrayAsync());
        Assert.Empty(await setup.AuditEvents.ToArrayAsync());
        Assert.Empty(await setup.RealtimeOutbox.ToArrayAsync());
    }

    [Fact]
    public async Task ReversalPostStagingFailureRollsBackLedgerAuditAndOutbox()
    {
        await using var setup = CreateContext();
        var owner = await SeedAccountAsync(setup);
        var group = await SeedGroupAsync(setup, owner);
        var (game, participant) = await SeedGameAsync(setup, group, owner);
        var original = new FinancialEntryEntity
        {
            Id = Guid.NewGuid(),
            GameId = game.Id,
            ParticipantId = participant.Id,
            ActorAccountId = owner.Id,
            EntryType = FinancialEntryType.BuyIn,
            PointQuantity = 200,
            MinorUnitAmount = 10m,
            RecordedAt = DateTimeOffset.UtcNow,
            CorrelationId = "rollback-original",
        };
        setup.FinancialEntries.Add(original);
        await setup.SaveChangesAsync();
        var scope = new FinancialCommandScope(
            new ActorIdentity(owner.Issuer, owner.Subject),
            group.Id, game.Id, GroupOperation.ReverseTransactions,
            "game.financial-reversal.v1", "reversal-post-staging-failure",
            game.RowVersion, "reversal-post-staging-failure");

        await using var db = CreateContext();
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
             new FinancialCommandTransaction(db).ExecuteAsync<SyntheticRequest, SyntheticResult>(
                scope,
                new SyntheticRequest("post-staging-failure", 200),
                (_, _) => Task.FromResult(true),
                (accountId, _, _) =>
                {
                    var marker = new FinancialEntryEntity
                    {
                        Id = Guid.NewGuid(),
                        GameId = game.Id,
                        ParticipantId = participant.Id,
                        ActorAccountId = accountId,
                        EntryType = FinancialEntryType.Reversal,
                        MinorUnitAmount = 0,
                        PointQuantity = 0,
                        RecordedAt = DateTimeOffset.UtcNow,
                        CorrelationId = "rollback-marker",
                    };
                    db.FinancialEntries.Add(marker);
                    db.FinancialReversals.Add(new FinancialReversalEntity
                    {
                        GameId = game.Id,
                        ParticipantId = participant.Id,
                        OriginalEntryId = original.Id,
                        OriginalEntryType = FinancialEntryType.BuyIn,
                        ReversalEntryId = marker.Id,
                        ReversalEntryType = FinancialEntryType.Reversal,
                        Reason = "Synthetic rollback",
                    });
                    throw new InvalidOperationException("Post-staging synthetic failure.");
                },
                CancellationToken.None));

        setup.ChangeTracker.Clear();
        Assert.Equal(1, (await setup.Games.SingleAsync(item => item.Id == game.Id)).RowVersion);
        Assert.Single(await setup.FinancialEntries.ToArrayAsync());
        Assert.Empty(await setup.FinancialReversals.ToArrayAsync());
        Assert.Empty(await setup.FinancialCommands.ToArrayAsync());
        Assert.Empty(await setup.AuditEvents.ToArrayAsync());
        Assert.Empty(await setup.RealtimeOutbox.ToArrayAsync());
    }

    [Fact]
    public async Task ScopedKeysAllowMultipleEntriesAndReuseAcrossGames()
    {
        await using var setup = CreateContext();
        var actor = await SeedAccountAsync(setup);
        var group = await SeedGroupAsync(setup, actor);
        var (firstGame, firstParticipant) = await SeedGameAsync(setup, group, actor);
        var (secondGame, secondParticipant) = await SeedGameAsync(setup, group, actor);
        var key = "shared-synthetic-key";
        var request = new SyntheticRequest("scoped", 100);

        await using var firstDb = CreateContext();
        var first = await new FinancialCommandTransaction(firstDb).ExecuteAsync(
            Scope(actor, group, firstGame) with { IdempotencyKey = key }, request,
            (_, _) => Task.FromResult(true),
            async (accountId, version, cancellationToken) =>
            {
                var result = await AddEntryAsync(firstDb, actor.Id, group.Id, firstGame.Id,
                    firstParticipant.Id, accountId, version, "first", request, cancellationToken);
                await AddEntryAsync(firstDb, actor.Id, group.Id, firstGame.Id,
                    firstParticipant.Id, accountId, version, "second", request, cancellationToken);
                return result;
            }, CancellationToken.None);
        Assert.Equal(FinancialCommandStatus.Succeeded, first.Status);

        await using var secondDb = CreateContext();
        var second = await new FinancialCommandTransaction(secondDb).ExecuteAsync(
            Scope(actor, group, secondGame) with { IdempotencyKey = key }, request,
            (_, _) => Task.FromResult(true),
            (accountId, version, cancellationToken) =>
                AddEntryAsync(secondDb, actor.Id, group.Id, secondGame.Id,
                    secondParticipant.Id, accountId, version, "third", request, cancellationToken),
            CancellationToken.None);
        Assert.Equal(FinancialCommandStatus.Succeeded, second.Status);

        var entries = await setup.FinancialEntries.AsNoTracking().ToArrayAsync();
        Assert.Equal(3, entries.Length);
        Assert.All(entries, entry => Assert.Equal(key, entry.IdempotencyKey));
        Assert.All(entries, entry => Assert.NotNull(entry.FinancialCommandId));
        Assert.Equal(2, entries.Select(entry => entry.FinancialCommandId).Distinct().Count());
        Assert.Equal(2, await setup.RealtimeOutbox.CountAsync());

        var rollbackFailure = await Assert.ThrowsAnyAsync<Exception>(
            () => setup.Database.MigrateAsync("20261222181230_Real01Realtime"));
        Assert.True(rollbackFailure is PostgresException
            || rollbackFailure.InnerException is PostgresException);
        setup.ChangeTracker.Clear();
        Assert.Equal(3, await setup.FinancialEntries.CountAsync());
        Assert.Equal(2, await setup.FinancialCommands.CountAsync());
    }

    [Fact]
    public async Task DirectPlayerCannotWriteAnotherParticipantsEntry()
    {
        await using var setup = CreateContext();
        var owner = await SeedAccountAsync(setup);
        var player = await SeedAccountAsync(setup);
        var group = await SeedGroupAsync(setup, owner);
        group.PlayerEntryMode = PlayerEntryMode.Direct;
        setup.Memberships.Add(new MembershipEntity
        {
            Id = Guid.NewGuid(),
            GroupId = group.Id,
            AccountId = player.Id,
            Role = GroupRole.Player,
        });
        await setup.SaveChangesAsync();
        var (game, ownerParticipant) = await SeedGameAsync(setup, group, owner);
        var scope = Scope(player, group, game);
        var request = new SyntheticRequest("other-participant", 100);

        await using var db = CreateContext();
        var result = await new FinancialCommandTransaction(db).ExecuteAsync(
            scope, request, (_, _) => Task.FromResult(true),
            (accountId, version, cancellationToken) =>
                AddEntryAsync(db, player.Id, group.Id, game.Id,
                    ownerParticipant.Id, accountId, version, "denied", request, cancellationToken),
            CancellationToken.None);

        Assert.Equal(FinancialCommandStatus.Forbidden, result.Status);
        Assert.Equal(0, await setup.FinancialEntries.CountAsync());
        Assert.Equal(0, await setup.FinancialCommands.CountAsync());
        Assert.Equal(0, await setup.RealtimeOutbox.CountAsync());
        setup.ChangeTracker.Clear();
        Assert.Equal(game.RowVersion, (await setup.Games.SingleAsync()).RowVersion);

        var profile = new ProfileEntity
        {
            Id = Guid.NewGuid(),
            GroupId = group.Id,
            AccountId = player.Id,
            DisplayName = "Synthetic self-entry player",
        };
        var participant = new GameParticipantEntity
        {
            Id = Guid.NewGuid(),
            GameId = game.Id,
            GroupId = group.Id,
            ProfileId = profile.Id,
            JoinOrder = 2,
        };
        setup.AddRange(profile, participant);
        await setup.SaveChangesAsync();
        await using var selfDb = CreateContext();
        var self = await new FinancialCommandTransaction(selfDb).ExecuteAsync(
            scope with { IdempotencyKey = scope.IdempotencyKey + "-self" },
            request, (_, _) => Task.FromResult(true),
            (accountId, version, cancellationToken) =>
                AddEntryAsync(selfDb, player.Id, group.Id, game.Id,
                    participant.Id, accountId, version, "self", request, cancellationToken),
            CancellationToken.None);
        Assert.Equal(FinancialCommandStatus.Forbidden, self.Status);
        Assert.Equal(0, await setup.FinancialEntries.CountAsync());
    }

    [Fact]
    public async Task OrganizerDowngradedToPlayerCannotReplayAnotherPersonsEntry()
    {
        await using var setup = CreateContext();
        var owner = await SeedAccountAsync(setup);
        var actor = await SeedAccountAsync(setup);
        var group = await SeedGroupAsync(setup, owner);
        group.PlayerEntryMode = PlayerEntryMode.Direct;
        var membership = new MembershipEntity
        {
            Id = Guid.NewGuid(),
            GroupId = group.Id,
            AccountId = actor.Id,
            Role = GroupRole.Organizer,
        };
        setup.Memberships.Add(membership);
        await setup.SaveChangesAsync();
        var (game, participant) = await SeedGameAsync(setup, group, owner);
        var scope = Scope(actor, group, game);
        var request = new SyntheticRequest("other-participant", 100);

        await using (var db = CreateContext())
        {
            var first = await new FinancialCommandTransaction(db).ExecuteAsync(
                scope, request, (_, _) => Task.FromResult(true),
                (accountId, version, cancellationToken) =>
                    AddEntryAsync(db, actor.Id, group.Id, game.Id,
                        participant.Id, accountId, version, "organizer", request, cancellationToken),
                CancellationToken.None);
            Assert.Equal(FinancialCommandStatus.Succeeded, first.Status);
        }

        membership.Role = GroupRole.Player;
        var profile = await setup.Profiles.SingleAsync(item => item.Id == participant.ProfileId);
        profile.AccountId = null;
        await setup.SaveChangesAsync();
        await using var replayDb = CreateContext();
        var replay = await new FinancialCommandTransaction(replayDb)
            .ExecuteAsync<SyntheticRequest, SyntheticResult>(
                scope, request, (_, _) => Task.FromResult(true),
                (_, _, _) => throw new InvalidOperationException("Unauthorized replay must not execute."),
                CancellationToken.None);
        Assert.Equal(FinancialCommandStatus.Forbidden, replay.Status);
    }

    [Theory]
    [InlineData("games", "UPDATE")]
    [InlineData("financial_commands", "INSERT")]
    [InlineData("financial_entries", "INSERT")]
    [InlineData("audit_events", "INSERT")]
    [InlineData("poker_groups", "UPDATE")]
    [InlineData("realtime_outbox", "INSERT")]
    [InlineData("financial_commands", "UPDATE")]
    public async Task FailureAtEachWriteRollsBackAllChanges(string table, string operation)
    {
        await using var setup = CreateContext();
        var actor = await SeedAccountAsync(setup);
        var group = await SeedGroupAsync(setup, actor);
        var (game, participant) = await SeedGameAsync(setup, group, actor);
        var originalVersion = game.RowVersion;
        var scope = new FinancialCommandScope(
            new ActorIdentity(actor.Issuer, actor.Subject),
            group.Id,
            game.Id,
            GroupOperation.RecordBuyInsAndReturns,
            "synthetic-buy-in",
            "rollback-" + Guid.NewGuid().ToString("N"),
            originalVersion,
            "rollback-txn-01");
        await InstallFailureTriggerAsync(table, operation);

        await using var db = CreateContext();
        var transaction = new FinancialCommandTransaction(db);
        var failure = await Assert.ThrowsAnyAsync<Exception>(() =>
            transaction.ExecuteAsync(
                scope,
                new SyntheticRequest("rollback-ledger", 25),
                (_, _) => Task.FromResult(true),
                (accountId, version, cancellationToken) =>
                {
                    return AddEntryAsync(db, actor.Id, group.Id, game.Id,
                        participant.Id, accountId, version, "rollback-child",
                        new SyntheticRequest("rollback-ledger", 25),
                        cancellationToken);
                },
                CancellationToken.None));

        var postgres = failure as PostgresException
            ?? Assert.IsType<PostgresException>(failure.InnerException);
        Assert.Equal("P0001", postgres.SqlState);
        Assert.Equal($"TXN-01 synthetic failure on {table} {operation}", postgres.MessageText);
        setup.ChangeTracker.Clear();
        Assert.Equal(originalVersion, (await setup.Games.SingleAsync(
            item => item.Id == game.Id)).RowVersion);
        Assert.Equal(group.RealtimeVersion, (await setup.Groups.SingleAsync(
            item => item.Id == group.Id)).RealtimeVersion);
        Assert.Empty(await setup.FinancialEntries
            .Where(entry => entry.GameId == game.Id)
            .ToArrayAsync());
        Assert.Empty(await setup.FinancialCommands
            .Where(command => command.GameId == game.Id)
            .ToArrayAsync());
        Assert.Empty(await setup.AuditEvents
            .Where(audit => audit.TargetGroupId == group.Id)
            .ToArrayAsync());
        Assert.Empty(await setup.RealtimeOutbox
            .Where(item => item.GroupId == group.Id)
            .ToArrayAsync());
    }

    [Fact]
    public async Task Mny01OverflowRollsBackTheFinancialCommand()
    {
        await using var setup = CreateContext();
        var actor = await SeedAccountAsync(setup);
        var group = await SeedGroupAsync(setup, actor);
        var (game, participant) = await SeedGameAsync(setup, group, actor);
        var scope = Scope(actor, group, game);
        await using var db = CreateContext();
        var transaction = new FinancialCommandTransaction(db);

        await Assert.ThrowsAsync<OverflowException>(() => transaction.ExecuteAsync(
            scope,
            new SyntheticRequest("mny01-overflow", 1),
            (_, _) => Task.FromResult(true),
            (accountId, _, _) =>
            {
                db.FinancialEntries.Add(new FinancialEntryEntity
                {
                    Id = Guid.NewGuid(),
                    GameId = game.Id,
                    ParticipantId = participant.Id,
                    EntryType = FinancialEntryType.BuyIn,
                    MinorUnitAmount = 1,
                    ActorAccountId = accountId,
                    CorrelationId = "mny01-overflow",
                    RecordedAt = DateTimeOffset.UtcNow,
                });
                SettlementMoney.Allocate(
                [
                    new(Guid.NewGuid(), 1, -100_000_000_000, 0),
                    new(Guid.NewGuid(), 2, 100_000_000_000, 0),
                ], 100_000m, 2, 2);
                return Task.FromResult(new SyntheticResult(Guid.NewGuid(), "unexpected"));
            },
            CancellationToken.None));

        setup.ChangeTracker.Clear();
        Assert.Equal(game.RowVersion, (await setup.Games.SingleAsync()).RowVersion);
        Assert.Equal(group.RealtimeVersion, (await setup.Groups.SingleAsync()).RealtimeVersion);
        Assert.Empty(await setup.FinancialCommands.ToArrayAsync());
        Assert.Empty(await setup.FinancialEntries.ToArrayAsync());
        Assert.Empty(await setup.AuditEvents.ToArrayAsync());
        Assert.Empty(await setup.RealtimeOutbox.ToArrayAsync());
    }

    [Theory]
    [InlineData(-9_999_999_999_999_999)]
    [InlineData(9_999_999_999_999_999)]
    public async Task Mny01MinorUnitsAndSyntheticResultRoundTripThroughPostgres(long minorUnits)
    {
        await using var setup = CreateContext();
        var actor = await SeedAccountAsync(setup);
        var group = await SeedGroupAsync(setup, actor);
        var (game, participant) = await SeedGameAsync(setup, group, actor);
        var allocation = SettlementMoney.Allocate(
        [
            new(participant.Id, 1, 0, minorUnits),
            new(Guid.NewGuid(), 2, 0, -minorUnits),
        ], 10m, 2, 200);
        var scope = Scope(actor, group, game) with
        {
            Operation = GroupOperation.MakeFinancialAdjustments,
            CommandType = "synthetic-mny01-storage",
        };
        await using var db = CreateContext();
        var transaction = new FinancialCommandTransaction(db);
        var committed = await transaction.ExecuteAsync(
            scope,
            new SyntheticRequest("mny01-exact-storage", 1),
            (_, _) => Task.FromResult(true),
            (accountId, _, _) =>
            {
                db.FinancialEntries.Add(new FinancialEntryEntity
                {
                    Id = Guid.NewGuid(),
                    GameId = game.Id,
                    ParticipantId = participant.Id,
                    EntryType = FinancialEntryType.Adjustment,
                    MinorUnitAmount = allocation[0].MinorUnits,
                    ActorAccountId = accountId,
                    CorrelationId = "mny01-storage",
                    RecordedAt = DateTimeOffset.UtcNow,
                });
                return Task.FromResult(SyntheticMoneyDto.FromMinorUnits("USD", allocation[0].MinorUnits));
            },
            CancellationToken.None);

        Assert.Equal(FinancialCommandStatus.Succeeded, committed.Status);
        setup.ChangeTracker.Clear();
        var entry = await setup.FinancialEntries.SingleAsync();
        var command = await setup.FinancialCommands.SingleAsync();
        var storedResult = JsonSerializer.Deserialize<SyntheticMoneyDto>(command.ResultJson);
        Assert.Equal((decimal)minorUnits, entry.MinorUnitAmount);
        Assert.Equal(SyntheticMoneyDto.FromMinorUnits("USD", minorUnits), storedResult);
        Assert.Equal(storedResult, committed.Value);
    }

    private PokerDbContext CreateContext(params IInterceptor[] interceptors)
    {
        var builder = new DbContextOptionsBuilder<PokerDbContext>()
            .UseNpgsql(_testConnectionString);
        if (interceptors.Length > 0)
        {
            builder.AddInterceptors(interceptors);
        }
        return new PokerDbContext(builder.Options);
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
        string name = "Synthetic TXN-01 group")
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
            Role = GroupRole.Owner,
        });
        await db.SaveChangesAsync();
        await db.Entry(group).ReloadAsync();
        return group;
    }

    private static async Task<(GameEntity Game, GameParticipantEntity Participant)>
        SeedGameAsync(PokerDbContext db, PokerGroupEntity group, UserAccountEntity actor)
    {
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
            RowVersion = 1,
        };
        var profile = await db.Profiles.SingleOrDefaultAsync(
            item => item.GroupId == group.Id && item.AccountId == actor.Id);
        if (profile is null)
        {
            profile = new ProfileEntity
            {
                Id = Guid.NewGuid(),
                GroupId = group.Id,
                AccountId = actor.Id,
                DisplayName = "Synthetic TXN-01 participant",
                Version = 1,
            };
            db.Profiles.Add(profile);
        }
        var participant = new GameParticipantEntity
        {
            Id = Guid.NewGuid(),
            GameId = game.Id,
            ProfileId = profile.Id,
            GroupId = group.Id,
            JoinOrder = 1,
            IsHost = true,
        };
        db.Games.Add(game);
        db.GameParticipants.Add(participant);
        await db.SaveChangesAsync();
        await db.Entry(game).ReloadAsync();
        return (game, participant);
    }

    private static FinancialCommandScope Scope(
        UserAccountEntity actor,
        PokerGroupEntity group,
        GameEntity game)
    {
        return new FinancialCommandScope(
            new ActorIdentity(actor.Issuer, actor.Subject),
            group.Id,
            game.Id,
            GroupOperation.RecordBuyInsAndReturns,
            "synthetic-buy-in",
            "txn01-" + Guid.NewGuid().ToString("N"),
            game.RowVersion,
            "txn01-correlation-" + Guid.NewGuid().ToString("N"));
    }

    private static async Task<SyntheticResult> AddEntryAsync(
        PokerDbContext db,
        Guid actorId,
        Guid groupId,
        Guid gameId,
        Guid participantId,
        Guid accountId,
        long version,
        string label,
        SyntheticRequest request,
        CancellationToken cancellationToken)
    {
        Assert.True(accountId == actorId);
        Assert.True(version >= 1);
        var entry = new FinancialEntryEntity
        {
            Id = Guid.NewGuid(),
            GameId = gameId,
            ParticipantId = participantId,
            EntryType = FinancialEntryType.BuyIn,
            MinorUnitAmount = request.Amount,
            PointQuantity = 200,
            IdempotencyKey = "child-" + label,
            CorrelationId = "child-" + label,
            ActorAccountId = accountId,
            RecordedAt = DateTimeOffset.UtcNow,
        };
        db.FinancialEntries.Add(entry);
        return new SyntheticResult(entry.Id, label);
    }

    private async Task InstallFailureTriggerAsync(string table, string operation)
    {
        await using var db = CreateContext();
        var sql = $"""
CREATE FUNCTION txn01_fail_write()
RETURNS trigger
LANGUAGE plpgsql
AS $$
BEGIN
    RAISE EXCEPTION 'TXN-01 synthetic failure on {table} {operation}' USING ERRCODE = 'P0001';
END;
$$;
CREATE TRIGGER txn01_fail_write_trigger
BEFORE {operation} ON "{table}"
FOR EACH ROW EXECUTE FUNCTION txn01_fail_write();
""";
        await db.Database.ExecuteSqlRawAsync(sql);
    }

    private sealed record SyntheticRequest(string Label, decimal Amount);

    private sealed record SyntheticResult(Guid EntryId, string Label);
}
