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
    private const string ExpenseDefaultsCommandType = "game.expense-defaults.v1";
    private const string ReversalCommandType = "game.financial-reversal.v1";
    private const string AutoAdjustmentOverflowMarker = "{\"AutoAdjustmentOverflow\":true}";
    private static readonly JsonSerializerOptions AutoAdjustmentReplayOptions = new()
    {
        Converters = { new AutoAdjustmentReceiptReplayConverter() },
    };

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
        if (scope.CommandType == ExpenseDefaultsCommandType
            && scope.Operation != GroupOperation.ManageExpenses)
        {
            throw new ArgumentException("Expense defaults require expense-management authorization.", nameof(scope));
        }
        var resultOptions = scope.CommandType == "game.auto-adjustment.v1"
            && typeof(TResult) == typeof(AutoAdjustmentReceipt)
                ? AutoAdjustmentReplayOptions : null;
        object fingerprintRequest = request;
        if (request is ExpenseRequest { UseGameDefaults: not true } expenseRequest)
        {
            fingerprintRequest = new
            {
                expenseRequest.Amount,
                expenseRequest.Description,
                expenseRequest.Category,
                expenseRequest.Note,
                expenseRequest.PayerParticipantId,
                expenseRequest.ContributorParticipantIds,
                expenseRequest.ExpectedVersion,
            };
        }
        var fingerprintBytes = JsonSerializer.SerializeToUtf8Bytes(
            new { scope.CommandType, scope.Operation, scope.ExpectedVersion, Request = fingerprintRequest });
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

        bool allowed(GroupOperation operation) => GroupAuthorizationPolicy.Evaluate(
            membership.Role, operation, group.PlayerEntryMode,
            membership.OrganizerPermissions, true, group.IsArchived) == GroupAccessDecision.Allowed;
        var isReversalCommand = scope.Operation == GroupOperation.ReverseTransactions
            && scope.CommandType == ReversalCommandType;
        var canReverseTransactions = allowed(GroupOperation.ReverseTransactions);
        var canReverseAdjustments = allowed(GroupOperation.MakeFinancialAdjustments);
        if (!allowed(scope.Operation) && !(isReversalCommand && canReverseAdjustments))
            return new(FinancialCommandStatus.Forbidden);

        var gameExists = await db.Games.AsNoTracking().AnyAsync(
            game => game.Id == scope.GameId && game.GroupId == scope.GroupId,
            cancellationToken);
        if (!gameExists)
            return new(FinancialCommandStatus.NotFound);
        if (isReversalCommand && (!canReverseTransactions || !canReverseAdjustments))
        {
            if (request is not ReversalRequest reversalRequest)
                throw new ArgumentException("A reversal command requires a reversal request.", nameof(request));
            var originalType = await db.FinancialEntries.AsNoTracking()
                .Where(entry => entry.Id == reversalRequest.OriginalEntryId
                    && entry.GameId == scope.GameId
                    && entry.ParticipantId == reversalRequest.ParticipantId)
                .Select(entry => (FinancialEntryType?)entry.EntryType)
                .SingleOrDefaultAsync(cancellationToken);
            if (originalType is null
                || (originalType == FinancialEntryType.Adjustment
                    ? !canReverseAdjustments
                    : !canReverseTransactions))
                return new(FinancialCommandStatus.Forbidden);
            if (originalType == FinancialEntryType.Return && !canReverseAdjustments
                && await db.ReturnAdjustmentLinks.AsNoTracking().AnyAsync(
                    link => link.GameId == scope.GameId
                        && link.ReturnEntryId == reversalRequest.OriginalEntryId,
                    cancellationToken))
                return new(FinancialCommandStatus.Forbidden);
        }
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
            if (previous.AutoAdjustmentResultJson is not null && resultOptions is null)
                throw new InvalidOperationException("Unexpected automatic adjustment replay data.");
            return new(FinancialCommandStatus.Succeeded,
                JsonSerializer.Deserialize<TResult>(
                    previous.AutoAdjustmentResultJson ?? previous.ResultJson, resultOptions));
        }

        if (await db.FinancialEntries.AsNoTracking().AnyAsync(
            entry => entry.ActorAccountId == account.Id
                && entry.IdempotencyKey == scope.IdempotencyKey
                && entry.FinancialCommandId == null,
            cancellationToken))
            return new(FinancialCommandStatus.Conflict);

        if (group.RealtimeVersion == long.MaxValue)
            return new(FinancialCommandStatus.Conflict);
        int updated;
        if (scope.Operation == GroupOperation.ReverseTransactions)
        {
            updated = await db.Games.AsNoTracking().Where(game =>
                game.Id == scope.GameId
                && game.GroupId == scope.GroupId
                && game.State == GameState.Active
                && game.RowVersion == scope.ExpectedVersion).CountAsync(cancellationToken);
            if (updated != 1)
            {
                if (isReversalCommand && await db.Games.AsNoTracking().AnyAsync(game =>
                    game.Id == scope.GameId && game.GroupId == scope.GroupId
                    && game.RowVersion > scope.ExpectedVersion, cancellationToken))
                    return new(FinancialCommandStatus.StaleUncommitted);
                return new(FinancialCommandStatus.Conflict);
            }
        }
        else
        {
            updated = await db.Games
                .Where(game => game.Id == scope.GameId && game.GroupId == scope.GroupId
                    && game.State == GameState.Active
                    && game.RowVersion == scope.ExpectedVersion)
                .ExecuteUpdateAsync(setters => setters.SetProperty(
                    game => game.RowVersion, game => game.RowVersion + 1), cancellationToken);
            if (updated != 1)
            {
                if (scope.Operation == GroupOperation.MakeFinancialAdjustments
                    && await db.Games.AsNoTracking().AnyAsync(game =>
                        game.Id == scope.GameId && game.GroupId == scope.GroupId
                        && game.RowVersion > scope.ExpectedVersion, cancellationToken))
                    return new(FinancialCommandStatus.StaleUncommitted);
                return new(FinancialCommandStatus.Conflict);
            }
        }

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
        var resultJson = JsonSerializer.Serialize(result, resultOptions);
        if (resultJson.Length > 32768 && resultOptions is null)
            throw new InvalidOperationException("Financial command result exceeds the storage limit.");

        var isExpenseDefaultsCommand = scope.CommandType == ExpenseDefaultsCommandType;
        var stagedChanges = db.ChangeTracker.Entries()
            .Where(entry => entry.State is EntityState.Added or EntityState.Modified or EntityState.Deleted)
            .ToArray();
        if (stagedChanges.Any(entry =>
            entry.Entity switch
            {
                FinancialEntryEntity => entry.State != EntityState.Added,
                ExpenseContributorEntity => isExpenseDefaultsCommand
                    ? entry.State is not (EntityState.Added or EntityState.Modified or EntityState.Deleted)
                    : entry.State != EntityState.Added,
                GameExpenseDefaultContributorEntity => !isExpenseDefaultsCommand
                    || entry.State is not (EntityState.Added or EntityState.Deleted),
                FinancialReversalEntity => scope.Operation != GroupOperation.ReverseTransactions
                    || entry.State != EntityState.Added,
                ReturnAdjustmentLinkEntity => scope.Operation != GroupOperation.MakeFinancialAdjustments
                    || entry.State != EntityState.Added,
                GameEntity => true,
                SettlementProposalEntity proposal => scope.Operation != GroupOperation.ReverseTransactions
                    || entry.State != EntityState.Modified
                    || proposal.GameId != scope.GameId
                    || proposal.Status != SettlementProposalStatus.Cancelled,
                _ => true,
            }))
        {
            throw new InvalidOperationException("Financial command changes exceed the authorized operation scope.");
        }
        var entries = db.ChangeTracker.Entries<FinancialEntryEntity>()
            .Where(entry => entry.State == EntityState.Added).ToArray();
        var contributors = db.ChangeTracker.Entries<ExpenseContributorEntity>()
            .Where(entry => entry.State is EntityState.Added or EntityState.Modified or EntityState.Deleted)
            .Select(entry => entry.Entity)
            .ToArray();
        if (entries.Length == 0 && !isExpenseDefaultsCommand)
            throw new InvalidOperationException("A financial command must append at least one ledger entry.");
        if (isExpenseDefaultsCommand && entries.Length != 0)
            throw new InvalidOperationException("An expense-default command may not append financial entries.");
        var entriesById = entries.ToDictionary(entry => entry.Entity.Id, entry => entry.Entity);
        if (!isExpenseDefaultsCommand && contributors.Any(contributor =>
                !entriesById.TryGetValue(contributor.FinancialEntryId, out var expense)
                || expense.EntryType != FinancialEntryType.Expense
                || contributor.GameId != scope.GameId
                || contributor.ParticipantId == Guid.Empty))
        {
            throw new InvalidOperationException(
                "Expense contributors must belong to a new expense in the authorized command.");
        }
        if (isExpenseDefaultsCommand)
        {
            var contributorEntryIds = contributors
                .Select(contributor => contributor.FinancialEntryId)
                .Distinct()
                .ToArray();
            var validContributorEntryIds = contributorEntryIds.Length == 0
                ? Array.Empty<Guid>()
                : await db.FinancialEntries.AsNoTracking()
                    .Where(entry => contributorEntryIds.Contains(entry.Id)
                        && entry.GameId == scope.GameId
                        && entry.EntryType == FinancialEntryType.Expense
                        && entry.UsesGameDefaultContributors)
                    .Select(entry => entry.Id)
                    .ToArrayAsync(cancellationToken);
            if (contributors.Any(contributor =>
                    contributor.GameId != scope.GameId || contributor.ParticipantId == Guid.Empty)
                || validContributorEntryIds.Length != contributorEntryIds.Length)
            {
                throw new InvalidOperationException(
                    "Expense-default changes may only update allocations of default-linked expenses.");
            }
            if (db.ChangeTracker.Entries<GameExpenseDefaultContributorEntity>()
                .Where(entry => entry.State is EntityState.Added or EntityState.Deleted)
                .Any(entry => entry.Entity.GameId != scope.GameId || entry.Entity.ParticipantId == Guid.Empty))
            {
                throw new InvalidOperationException("Expense defaults are outside the authorized game.");
            }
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
                GroupOperation.ReverseTransactions => entry.Entity.EntryType == FinancialEntryType.Reversal,
                _ => false,
            };
            if (!matchesOperation)
                throw new InvalidOperationException("A financial entry does not match the authorized operation.");
            var entryContributors = contributors
                .Where(contributor => contributor.FinancialEntryId == entry.Entity.Id)
                .ToArray();
            var contributorIds = entryContributors
                .Select(contributor => contributor.ParticipantId)
                .ToArray();
            if (entry.Entity.EntryType == FinancialEntryType.Expense
                && (contributorIds.Length == 0
                    || contributorIds.Distinct().Count() != contributorIds.Length
                    || contributorIds.Count(id => id == entry.Entity.ParticipantId) != 1
                    || entryContributors.Any(contributor => contributor.ShareMinorUnits < 0)
                    || entryContributors.Aggregate(
                        0L,
                        (total, contributor) => checked(total + contributor.ShareMinorUnits))
                        != entry.Entity.MinorUnitAmount))
            {
                throw new InvalidOperationException(
                    "Expense shares must reconcile exactly and include the payer exactly once.");
            }
            if (entry.Entity.EntryType != FinancialEntryType.Expense && contributorIds.Length > 0)
                throw new InvalidOperationException("Only expense entries may have contributors.");
            entry.Entity.FinancialCommandId = command.Id;
            entry.Entity.IdempotencyKey = scope.IdempotencyKey;
        }
        if (scope.Operation == GroupOperation.MakeFinancialAdjustments)
        {
            var links = db.ChangeTracker.Entries<ReturnAdjustmentLinkEntity>()
                .Where(entry => entry.State == EntityState.Added)
                .Select(entry => entry.Entity)
                .ToArray();
            foreach (var entry in entries.Select(item => item.Entity)
                .Where(entry => scope.CommandType is "game.adjustment.v1" or "game.auto-adjustment.v1"
                    || links.Any(link => link.AdjustmentEntryId == entry.Id)))
            {
                var matching = links.Where(link => link.AdjustmentEntryId == entry.Id).ToArray();
                if (entry.PointQuantity == 0 || entry.MinorUnitAmount != 0
                    || string.IsNullOrWhiteSpace(entry.AdjustmentReason)
                    || entry.AdjustmentReason.Trim().Length > 500
                    || entry.AdjustmentLinkage is not (AdjustmentLinkage.Independent or AdjustmentLinkage.ReturnLinked)
                    || matching.Length != (entry.AdjustmentLinkage == AdjustmentLinkage.ReturnLinked ? 1 : 0))
                    throw new InvalidOperationException("Adjustment provenance or reason is invalid.");
                if (matching.Length == 1 && (matching[0].GameId != scope.GameId
                    || matching[0].ReturnEntryType != FinancialEntryType.Return
                    || matching[0].AdjustmentEntryType != FinancialEntryType.Adjustment
                    || !await db.FinancialEntries.AsNoTracking().AnyAsync(original =>
                        original.Id == matching[0].ReturnEntryId
                        && original.GameId == scope.GameId
                        && original.ParticipantId == entry.ParticipantId
                        && original.EntryType == FinancialEntryType.Return
                        && !db.FinancialReversals.Any(reversal =>
                            reversal.GameId == scope.GameId && reversal.OriginalEntryId == original.Id),
                        cancellationToken)))
                    throw new InvalidOperationException("An adjustment link must reference an active return of the same participant.");
            }
            if (links.Any(link => !entriesById.ContainsKey(link.AdjustmentEntryId)))
                throw new InvalidOperationException("An adjustment link must reference a new adjustment.");
        }
        if (scope.Operation == GroupOperation.ReverseTransactions)
        {
            var reversalLinks = db.ChangeTracker.Entries<FinancialReversalEntity>()
                .Where(entry => entry.State == EntityState.Added)
                .Select(entry => entry.Entity)
                .ToArray();
            var markerIds = entries
                .Where(entry => entry.Entity.EntryType == FinancialEntryType.Reversal)
                .Select(entry => entry.Entity.Id)
                .ToHashSet();
            if (reversalLinks.Length != markerIds.Count
                || reversalLinks.Select(link => link.ReversalEntryId).Distinct().Count() != markerIds.Count
                || reversalLinks.Any(link => !markerIds.Contains(link.ReversalEntryId)))
                throw new InvalidOperationException("Every reversal marker must have one original-entry link.");
            if (reversalLinks.Length == 0)
                throw new InvalidOperationException("A reversal command must link original and reversal entries.");
            if (isReversalCommand && (!canReverseTransactions || !canReverseAdjustments)
                && (request is not ReversalRequest reversalRequest
                    || reversalLinks.Length != 1
                    || reversalLinks[0].OriginalEntryId != reversalRequest.OriginalEntryId
                    || reversalLinks[0].ParticipantId != reversalRequest.ParticipantId))
                return new(FinancialCommandStatus.Forbidden);
            var reversalEntriesById = entries
                .Where(entry => entry.Entity.EntryType == FinancialEntryType.Reversal)
                .ToDictionary(entry => entry.Entity.Id);
            foreach (var link in reversalLinks)
            {
                if (link.GameId != scope.GameId
                    || !reversalEntriesById.TryGetValue(link.ReversalEntryId, out var reversalEntry)
                    || reversalEntry.Entity.ParticipantId != link.ParticipantId
                    || reversalEntry.Entity.EntryType != FinancialEntryType.Reversal
                    || reversalEntry.Entity.MinorUnitAmount != 0
                    || reversalEntry.Entity.PointQuantity != 0
                    || link.OriginalEntryType is not (FinancialEntryType.BuyIn
                        or FinancialEntryType.Return
                        or FinancialEntryType.Expense
                        or FinancialEntryType.Adjustment)
                    || link.ReversalEntryType != FinancialEntryType.Reversal
                    || string.IsNullOrWhiteSpace(link.Reason)
                    || link.Reason.Trim().Length > 500)
                    throw new InvalidOperationException("A reversal link is invalid.");
                if (link.OriginalEntryType == FinancialEntryType.Adjustment
                    ? !canReverseAdjustments
                    : !canReverseTransactions)
                    return new(FinancialCommandStatus.Forbidden);
                var originalExists = await db.FinancialEntries.AsNoTracking().AnyAsync(
                    entry => entry.Id == link.OriginalEntryId
                        && entry.GameId == scope.GameId
                        && entry.ParticipantId == link.ParticipantId
                        && entry.EntryType == link.OriginalEntryType,
                    cancellationToken);
                if (!originalExists)
                    throw new InvalidOperationException("A reversal link has no matching original entry.");
            }
            var proposals = db.ChangeTracker.Entries<SettlementProposalEntity>()
                .Where(entry => entry.State == EntityState.Modified)
                .Select(entry => entry.Entity)
                .ToArray();
            foreach (var proposal in proposals)
            {
                var originalStatus = db.Entry(proposal).Property(item => item.Status).OriginalValue;
                var originalSourceVersion =
                    db.Entry(proposal).Property(item => item.SourceGameVersion).OriginalValue;
                if (proposal.SourceGameVersion != originalSourceVersion)
                    throw new InvalidOperationException("Reversal may not rewrite settlement proposal provenance.");
                if (originalStatus != SettlementProposalStatus.Draft)
                    throw new InvalidOperationException("Only draft settlement previews may be cancelled.");
            }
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
        if (scope.Operation == GroupOperation.ReverseTransactions)
        {
            var reversalUpdated = await db.Games
                .Where(game => game.Id == scope.GameId
                    && game.GroupId == scope.GroupId
                    && game.State == GameState.Active
                    && game.RowVersion == scope.ExpectedVersion)
                .ExecuteUpdateAsync(setters => setters.SetProperty(
                    game => game.RowVersion, game => game.RowVersion + 1),
                    cancellationToken);
            if (reversalUpdated != 1)
                throw new InvalidOperationException("The reversal game version was not updated.");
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

        if (resultJson.Length > 32768)
        {
            command.ResultJson = AutoAdjustmentOverflowMarker;
            command.AutoAdjustmentResultJson = resultJson;
        }
        else
        {
            command.ResultJson = resultJson;
        }
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return new(FinancialCommandStatus.Succeeded, result);
    }
}
