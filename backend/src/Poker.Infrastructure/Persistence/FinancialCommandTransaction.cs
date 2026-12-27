using System.Data;
using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Poker.Application.Financial;
using Poker.Domain.Authorization;
using Poker.Infrastructure.Persistence.Entities;

namespace Poker.Infrastructure.Persistence;

public sealed class FinancialCommandTransaction(PokerDbContext db) : IFinancialCommandTransaction
{
    public async Task<FinancialCommandResult<TResult>> ExecuteAsync<TRequest, TResult>(
        FinancialCommandScope scope,
        TRequest request,
        Func<Guid, CancellationToken, Task<bool>> authorizeResource,
        Func<Guid, long, CancellationToken, Task<TResult>> apply,
        CancellationToken cancellationToken)
    {
        if (db.ChangeTracker.Entries().Any())
            throw new InvalidOperationException("Financial commands require a fresh database context.");
        try
        {
            return await ExecuteCoreAsync(scope, request, authorizeResource, apply, cancellationToken);
        }
        finally
        {
            db.ChangeTracker.Clear();
        }
    }

    private async Task<FinancialCommandResult<TResult>> ExecuteCoreAsync<TRequest, TResult>(
        FinancialCommandScope scope,
        TRequest request,
        Func<Guid, CancellationToken, Task<bool>> authorizeResource,
        Func<Guid, long, CancellationToken, Task<TResult>> apply,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(scope);
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(authorizeResource);
        ArgumentNullException.ThrowIfNull(apply);
        if (scope.Actor is null
            || scope.GroupId == Guid.Empty
            || scope.GameId == Guid.Empty
            || scope.ExpectedVersion <= 0
            || scope.ExpectedVersion == long.MaxValue
            || string.IsNullOrWhiteSpace(scope.IdempotencyKey)
            || scope.IdempotencyKey.Length > 128
            || string.IsNullOrWhiteSpace(scope.CommandType)
            || scope.CommandType.Length > 100
            || string.IsNullOrWhiteSpace(scope.CorrelationId)
            || scope.CorrelationId.Length > 128
            || scope.Operation is not (GroupOperation.RecordBuyInsAndReturns
                or GroupOperation.ManageExpenses
                or GroupOperation.MakeFinancialAdjustments
                or GroupOperation.ReverseTransactions))
        {
            throw new ArgumentException("Invalid financial command scope.", nameof(scope));
        }
        var fingerprintBytes = JsonSerializer.SerializeToUtf8Bytes(
            new { scope.CommandType, scope.Operation, scope.ExpectedVersion, Request = request });
        var fingerprint = Convert.ToHexString(SHA256.HashData(fingerprintBytes));

        await using var transaction = await db.Database.BeginTransactionAsync(
            IsolationLevel.ReadCommitted, cancellationToken);
        var group = await db.Groups.FromSqlInterpolated(
            $"SELECT * FROM \"poker_groups\" WHERE \"Id\" = {scope.GroupId} FOR UPDATE")
            .SingleOrDefaultAsync(cancellationToken);
        if (group is null)
            return new(FinancialCommandStatus.NotFound);

        var account = await db.UserAccounts.FromSqlInterpolated(
            $"SELECT * FROM \"user_accounts\" WHERE \"Issuer\" = {scope.Actor.Issuer} AND \"Subject\" = {scope.Actor.Subject} FOR UPDATE")
            .SingleOrDefaultAsync(cancellationToken);
        if (account is null || account.DeletedAt is not null)
            return new(FinancialCommandStatus.NotFound);

        var membership = await db.Memberships.FromSqlInterpolated(
            $"SELECT * FROM \"memberships\" WHERE \"GroupId\" = {scope.GroupId} AND \"AccountId\" = {account.Id} FOR UPDATE")
            .SingleOrDefaultAsync(cancellationToken);
        if (membership is null || membership.RevokedAt is not null)
            return new(FinancialCommandStatus.NotFound);

        if (GroupAuthorizationPolicy.Evaluate(
            membership.Role, scope.Operation, group.PlayerEntryMode,
            membership.OrganizerPermissions, true, group.IsArchived) != GroupAccessDecision.Allowed)
            return new(FinancialCommandStatus.Forbidden);

        if (scope.Operation == GroupOperation.ReverseTransactions)
            throw new NotSupportedException("Financial reversals require validated original-entry linkage.");

        var gameExists = await db.Games.AsNoTracking().AnyAsync(
            game => game.Id == scope.GameId && game.GroupId == scope.GroupId,
            cancellationToken);
        if (!gameExists)
            return new(FinancialCommandStatus.NotFound);
        void RejectCallbackSave(object? _, SavingChangesEventArgs __) =>
            throw new InvalidOperationException("Financial command callbacks must not save changes.");

        bool resourceAllowed;
        db.SavingChanges += RejectCallbackSave;
        try
        {
            resourceAllowed = await authorizeResource(account.Id, cancellationToken);
        }
        finally
        {
            db.SavingChanges -= RejectCallbackSave;
        }
        if (!resourceAllowed)
            return new(FinancialCommandStatus.Forbidden);
        if (db.ChangeTracker.HasChanges())
            throw new InvalidOperationException("Resource authorization must not change database state.");

        var previous = await db.FinancialCommands.AsNoTracking().SingleOrDefaultAsync(
            command => command.GroupId == scope.GroupId
                && command.GameId == scope.GameId
                && command.ActorAccountId == account.Id
                && command.IdempotencyKey == scope.IdempotencyKey,
            cancellationToken);
        if (previous is not null)
        {
            if (membership.Role == GroupRole.Player
                && await (from entry in db.FinancialEntries.AsNoTracking()
                          join participant in db.GameParticipants.AsNoTracking()
                              on new { entry.ParticipantId, entry.GameId }
                              equals new { ParticipantId = participant.Id, participant.GameId }
                          join profile in db.Profiles.AsNoTracking()
                              on participant.ProfileId equals profile.Id
                          where entry.FinancialCommandId == previous.Id
                              && profile.AccountId != account.Id
                          select entry.Id).AnyAsync(cancellationToken))
                return new(FinancialCommandStatus.Forbidden);
            if (previous.Fingerprint != fingerprint)
                return new(FinancialCommandStatus.Conflict);
            return new(FinancialCommandStatus.Succeeded,
                JsonSerializer.Deserialize<TResult>(previous.ResultJson));
        }

        if (await db.FinancialEntries.AsNoTracking().AnyAsync(
            entry => entry.ActorAccountId == account.Id
                && entry.IdempotencyKey == scope.IdempotencyKey
                && entry.FinancialCommandId == null,
            cancellationToken))
            return new(FinancialCommandStatus.Conflict);

        if (group.RealtimeVersion == long.MaxValue)
            return new(FinancialCommandStatus.Conflict);
        var updated = await db.Games
            .Where(game => game.Id == scope.GameId && game.GroupId == scope.GroupId
                && game.State == GameState.Active
                && game.RowVersion == scope.ExpectedVersion)
            .ExecuteUpdateAsync(setters => setters.SetProperty(
                game => game.RowVersion, game => game.RowVersion + 1), cancellationToken);
        if (updated != 1)
            return new(FinancialCommandStatus.Conflict);

        var version = scope.ExpectedVersion + 1;
        var command = new FinancialCommandEntity
        {
            Id = Guid.NewGuid(),
            GroupId = scope.GroupId,
            GameId = scope.GameId,
            ActorAccountId = account.Id,
            IdempotencyKey = scope.IdempotencyKey,
            Fingerprint = fingerprint,
            ResultJson = "{}",
            ResultVersion = version,
            CreatedAt = DateTimeOffset.UtcNow,
        };
        db.FinancialCommands.Add(command);
        await db.SaveChangesAsync(cancellationToken);

        TResult result;
        db.SavingChanges += RejectCallbackSave;
        try
        {
            result = await apply(account.Id, version, cancellationToken);
        }
        finally
        {
            db.SavingChanges -= RejectCallbackSave;
        }
        var resultJson = JsonSerializer.Serialize(result);
        if (resultJson.Length > 32768)
            throw new InvalidOperationException("Financial command result exceeds the storage limit.");

        var stagedChanges = db.ChangeTracker.Entries()
            .Where(entry => entry.State is EntityState.Added or EntityState.Modified or EntityState.Deleted)
            .ToArray();
        if (stagedChanges.Any(entry =>
            entry.Entity switch
            {
                FinancialEntryEntity => entry.State != EntityState.Added,
                ExpenseContributorEntity => entry.State != EntityState.Added,
                _ => true,
            }))
        {
            throw new InvalidOperationException(
                "A financial command may only append ledger entries and expense contributors.");
        }
        var entries = db.ChangeTracker.Entries<FinancialEntryEntity>()
            .Where(entry => entry.State == EntityState.Added).ToArray();
        var contributors = db.ChangeTracker.Entries<ExpenseContributorEntity>()
            .Where(entry => entry.State == EntityState.Added)
            .Select(entry => entry.Entity)
            .ToArray();
        if (entries.Length == 0)
            throw new InvalidOperationException("A financial command must append at least one ledger entry.");
        var entriesById = entries.ToDictionary(entry => entry.Entity.Id, entry => entry.Entity);
        if (contributors.Any(contributor =>
            !entriesById.TryGetValue(contributor.FinancialEntryId, out var expense)
            || expense.EntryType != FinancialEntryType.Expense
            || contributor.GameId != scope.GameId
            || contributor.ParticipantId == Guid.Empty))
        {
            throw new InvalidOperationException(
                "Expense contributors must belong to a new expense in the authorized command.");
        }
        foreach (var entry in entries)
        {
            if (entry.Entity.GameId != scope.GameId || entry.Entity.ActorAccountId != account.Id
                || entry.Entity.FinancialCommandId is not null)
                throw new InvalidOperationException("A financial entry is outside the authorized command scope.");
            var matchesOperation = scope.Operation switch
            {
                GroupOperation.RecordBuyInsAndReturns => entry.Entity.EntryType is
                    FinancialEntryType.BuyIn or FinancialEntryType.Return,
                GroupOperation.ManageExpenses => entry.Entity.EntryType == FinancialEntryType.Expense,
                GroupOperation.MakeFinancialAdjustments => entry.Entity.EntryType == FinancialEntryType.Adjustment,
                _ => false,
            };
            if (!matchesOperation)
                throw new InvalidOperationException("A financial entry does not match the authorized operation.");
            var entryContributors = contributors
                .Where(contributor => contributor.FinancialEntryId == entry.Entity.Id)
                .Select(contributor => contributor.ParticipantId)
                .ToArray();
            if (entry.Entity.EntryType == FinancialEntryType.Expense
                && (entryContributors.Length == 0
                    || entryContributors.Distinct().Count() != entryContributors.Length
                    || !entryContributors.Contains(entry.Entity.ParticipantId)))
            {
                throw new InvalidOperationException(
                    "An expense must include its payer exactly once among its contributors.");
            }
            if (entry.Entity.EntryType != FinancialEntryType.Expense && entryContributors.Length > 0)
                throw new InvalidOperationException("Only expense entries may have contributors.");
            entry.Entity.FinancialCommandId = command.Id;
            entry.Entity.IdempotencyKey = scope.IdempotencyKey;
        }
        if (membership.Role == GroupRole.Player && entries.Length > 0)
        {
            var participantIds = entries.Select(entry => entry.Entity.ParticipantId).Distinct().ToArray();
            var ownedCount = await (from participant in db.GameParticipants.AsNoTracking()
                                    join profile in db.Profiles.AsNoTracking()
                                        on participant.ProfileId equals profile.Id
                                    where participant.GameId == scope.GameId
                                        && participantIds.Contains(participant.Id)
                                        && profile.AccountId == account.Id
                                    select participant.Id).CountAsync(cancellationToken);
            if (ownedCount != participantIds.Length)
                return new(FinancialCommandStatus.Forbidden);
        }
        await db.SaveChangesAsync(cancellationToken);

        db.AuditEvents.Add(new AuditEventEntity
        {
            Id = Guid.NewGuid(),
            ActorAccountId = account.Id,
            TargetGroupId = scope.GroupId,
            Operation = scope.CommandType,
            Target = scope.GameId.ToString("N"),
            OccurredAt = DateTimeOffset.UtcNow,
            CorrelationId = scope.CorrelationId,
            ResourceVersion = version,
            PayloadFingerprint = fingerprint,
        });
        await db.SaveChangesAsync(cancellationToken);

        if (!RealtimeOutboxWriter.TryRecord(db, group, "game", scope.GameId, version))
            throw new InvalidOperationException("Realtime version cannot be advanced.");
        await db.SaveChangesAsync(cancellationToken);

        command.ResultJson = resultJson;
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return new(FinancialCommandStatus.Succeeded, result);
    }
}
