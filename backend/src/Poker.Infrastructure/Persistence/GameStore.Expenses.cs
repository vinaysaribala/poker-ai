using System.Data;
using Microsoft.EntityFrameworkCore;
using Poker.Application.Authorization;
using Poker.Application.Financial;
using Poker.Domain.Authorization;
using Poker.Domain.Financial;
using Poker.Infrastructure.Persistence.Entities;

namespace Poker.Infrastructure.Persistence;

public sealed partial class GameStore
{
    public async Task<ExpenseLedger?> ReadExpensesAsync(
        ActorIdentity actor,
        Guid groupId,
        Guid gameId,
        CancellationToken cancellationToken)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(
            IsolationLevel.RepeatableRead, cancellationToken);
        var access = await membershipStore.GetAccessStateAsync(actor, groupId, cancellationToken);
        if (access is null)
            return null;

        var game = await db.Games.AsNoTracking().SingleOrDefaultAsync(
            item => item.Id == gameId && item.GroupId == groupId,
            cancellationToken);
        if (game is null)
            return null;

        bool Allowed(GroupOperation operation) => GroupAuthorizationPolicy.Evaluate(
            access.Role,
            operation,
            access.PlayerEntryMode,
            access.OrganizerPermissions,
            true,
            access.IsArchived) == GroupAccessDecision.Allowed;

        if (!await CanReadGameAsync(access, gameId, cancellationToken))
            return null;

        var reversedIds = await db.FinancialReversals.AsNoTracking()
            .Where(reversal => reversal.GameId == gameId)
            .Select(reversal => reversal.OriginalEntryId)
            .ToArrayAsync(cancellationToken);
        var entries = await db.FinancialEntries.AsNoTracking()
            .Where(entry => entry.GameId == gameId
                && entry.EntryType == FinancialEntryType.Expense
                && !reversedIds.Contains(entry.Id))
            .OrderBy(entry => entry.RecordedAt)
            .ThenBy(entry => entry.Id)
            .Select(entry => new
            {
                entry.Id,
                entry.ParticipantId,
                entry.ExpenseDescription,
                entry.ExpenseCategory,
                entry.ExpenseNote,
                entry.MinorUnitAmount,
                entry.UsesGameDefaultContributors,
                entry.RecordedAt,
            })
            .ToArrayAsync(cancellationToken);

        var entryIds = entries.Select(entry => entry.Id).ToArray();
        var contributors = await db.ExpenseContributors.AsNoTracking()
            .Where(contributor => contributor.GameId == gameId
                && entryIds.Contains(contributor.FinancialEntryId))
            .OrderBy(contributor => contributor.FinancialEntryId)
            .ThenBy(contributor => contributor.Participant.JoinOrder)
            .Select(contributor => new
            {
                contributor.FinancialEntryId,
                contributor.ParticipantId,
                contributor.ShareMinorUnits,
                contributor.Participant.JoinOrder,
            })
            .ToArrayAsync(cancellationToken);
        var contributorsByEntry = contributors
            .GroupBy(contributor => contributor.FinancialEntryId)
            .ToDictionary(
                group => group.Key,
                group => group.ToArray());
        var defaults = await ReadDefaultContributorIdsAsync(gameId, cancellationToken);
        var expenseItems = entries.Select(entry =>
        {
            if (string.IsNullOrWhiteSpace(entry.ExpenseDescription)
                || !contributorsByEntry.TryGetValue(entry.Id, out var expenseContributors)
                || expenseContributors.Count(item => item.ParticipantId == entry.ParticipantId) != 1
                || expenseContributors.Any(item => item.ShareMinorUnits < 0)
                || expenseContributors.Sum(item => item.ShareMinorUnits)
                    != checked(decimal.ToInt64(entry.MinorUnitAmount)))
            {
                throw new InvalidOperationException("The stored expense has invalid allocation or description data.");
            }
            return new ExpenseItem(
                entry.Id,
                entry.ParticipantId,
                entry.ExpenseDescription,
                entry.ExpenseCategory,
                entry.ExpenseNote,
                ExpenseRules.FormatMinorUnits(checked(decimal.ToInt64(entry.MinorUnitAmount)), game.CurrencyCode),
                game.CurrencyCode,
                expenseContributors
                    .OrderBy(item => item.JoinOrder)
                    .Select(item => item.ParticipantId)
                    .ToArray(),
                entry.UsesGameDefaultContributors,
                expenseContributors
                    .OrderBy(item => item.JoinOrder)
                    .Select(item => new ExpenseAllocationView(
                        item.ParticipantId,
                        item.ShareMinorUnits,
                        ExpenseRules.FormatMinorUnits(item.ShareMinorUnits, game.CurrencyCode)))
                    .ToArray(),
                entry.RecordedAt);
        }).ToArray();

        var ledger = new ExpenseLedger(
            game.RowVersion,
            game.State == GameState.Active && Allowed(GroupOperation.ManageExpenses),
            defaults,
            expenseItems);
        await transaction.CommitAsync(cancellationToken);
        return ledger;
    }

    public Task<FinancialCommandResult<ExpenseReceipt>> RecordExpenseAsync(
        ActorIdentity actor,
        Guid groupId,
        Guid gameId,
        ExpenseRequest request,
        string key,
        string correlation,
        CancellationToken cancellationToken)
    {
        if (request.ExpectedVersion is <= 0 or long.MaxValue
            || request.PayerParticipantId == Guid.Empty
            || string.IsNullOrWhiteSpace(key)
            || key.Length > 128
            || key.Any(character => character < '!' || character > '~' || character == ','))
        {
            throw new ExpenseValidationException(
                "Supply a payer, current version and a single idempotency key.");
        }

        var selectedContributorIds = request.UseGameDefaults == true
            ? Array.Empty<Guid>()
            : ExpenseRules.NormalizeContributorIds(
                request.PayerParticipantId,
                request.ContributorParticipantIds);
        Guid[] resolvedContributorIds = [];
        var scope = new FinancialCommandScope(
            actor,
            groupId,
            gameId,
            GroupOperation.ManageExpenses,
            "game.expense.v1",
            key,
            request.ExpectedVersion,
            correlation);

        return commands.ExecuteAsync(
            scope,
            request,
            async (_, token) =>
            {
                var selection = selectedContributorIds;
                if (request.UseGameDefaults == true)
                {
                    selection = await ReadDefaultContributorIdsAsync(gameId, token);
                    if (selection.Count == 0)
                        throw new ExpenseValidationException(
                            "Set nonempty game defaults before recording an expense with the default split.");
                }
                var normalized = ExpenseRules.NormalizeContributorIds(
                    request.PayerParticipantId,
                    selection);
                var validCount = await db.GameParticipants.AsNoTracking()
                    .Where(participant => participant.GameId == gameId
                        && participant.GroupId == groupId
                        && normalized.Contains(participant.Id))
                    .Select(participant => participant.Id)
                    .CountAsync(token);
                if (validCount != normalized.Count)
                    return false;
                resolvedContributorIds = normalized.ToArray();
                return true;
            },
            async (accountId, version, token) =>
            {
                var game = await db.Games.AsNoTracking().SingleAsync(
                    item => item.Id == gameId && item.GroupId == groupId,
                    token);
                var expense = ExpenseRules.Validate(
                    request.Amount,
                    game.CurrencyCode,
                    request.Description,
                    request.Category,
                    request.Note,
                    request.PayerParticipantId,
                    resolvedContributorIds);

                var participantOrder = await db.GameParticipants.AsNoTracking()
                    .Where(participant => participant.GameId == gameId)
                    .OrderBy(participant => participant.JoinOrder)
                    .Select(participant => new ExpenseParticipantOrder(
                        participant.Id,
                        participant.JoinOrder))
                    .ToArrayAsync(token);
                var allocations = ExpenseAllocation.Allocate(
                    expense.MinorUnits,
                    request.PayerParticipantId,
                    resolvedContributorIds,
                    participantOrder);
                if (allocations.Count != resolvedContributorIds.Length)
                    throw new InvalidOperationException("Authorized expense contributors changed during the command.");

                var entry = new FinancialEntryEntity
                {
                    Id = Guid.NewGuid(),
                    GameId = gameId,
                    ParticipantId = request.PayerParticipantId,
                    EntryType = FinancialEntryType.Expense,
                    MinorUnitAmount = expense.MinorUnits,
                    ExpenseDescription = expense.Description,
                    ExpenseCategory = expense.Category,
                    ExpenseNote = expense.Note,
                    UsesGameDefaultContributors = request.UseGameDefaults == true,
                    ActorAccountId = accountId,
                    RecordedAt = DateTimeOffset.UtcNow,
                    CorrelationId = correlation,
                };
                foreach (var allocation in allocations)
                {
                    entry.ExpenseContributors.Add(new ExpenseContributorEntity
                    {
                        FinancialEntryId = entry.Id,
                        GameId = gameId,
                        ParticipantId = allocation.ParticipantId,
                        ShareMinorUnits = allocation.MinorUnits,
                        FinancialEntry = entry,
                    });
                }
                db.FinancialEntries.Add(entry);

                return new ExpenseReceipt(
                    entry.Id,
                    expense.Amount,
                    expense.CurrencyCode,
                    version);
            },
            cancellationToken);
    }

    public Task<FinancialCommandResult<ExpenseDefaultsReceipt>> UpdateDefaultContributorsAsync(
        ActorIdentity actor,
        Guid groupId,
        Guid gameId,
        ExpenseDefaultsRequest request,
        string key,
        string correlation,
        CancellationToken cancellationToken)
    {
        if (request.ExpectedVersion is <= 0 or long.MaxValue
            || request.ContributorParticipantIds is null
            || request.ContributorParticipantIds.Any(id => id == Guid.Empty)
            || request.ContributorParticipantIds.Distinct().Count() != request.ContributorParticipantIds.Count
            || string.IsNullOrWhiteSpace(key)
            || key.Length > 128
            || key.Any(character => character < '!' || character > '~' || character == ','))
        {
            throw new ExpenseValidationException(
                "Supply unique game contributors, a current version and a single idempotency key.");
        }

        var requestedIds = request.ContributorParticipantIds.ToArray();
        var scope = new FinancialCommandScope(
            actor,
            groupId,
            gameId,
            GroupOperation.ManageExpenses,
            "game.expense-defaults.v1",
            key,
            request.ExpectedVersion,
            correlation);

        return commands.ExecuteAsync(
            scope,
            request,
            async (_, token) => await db.GameParticipants.AsNoTracking()
                .Where(participant => participant.GameId == gameId
                    && participant.GroupId == groupId
                    && requestedIds.Contains(participant.Id))
                .Select(participant => participant.Id)
                .CountAsync(token) == requestedIds.Length,
            async (_, version, token) =>
            {
                var orderedDefaultIds = await db.GameParticipants.AsNoTracking()
                    .Where(participant => participant.GameId == gameId
                        && requestedIds.Contains(participant.Id))
                    .OrderBy(participant => participant.JoinOrder)
                    .Select(participant => participant.Id)
                    .ToArrayAsync(token);
                if (orderedDefaultIds.Length != requestedIds.Length)
                    throw new InvalidOperationException("Authorized expense defaults changed during the command.");

                var reversedIds = await db.FinancialReversals.AsNoTracking()
                    .Where(reversal => reversal.GameId == gameId)
                    .Select(reversal => reversal.OriginalEntryId)
                    .ToArrayAsync(token);
                var linkedExpenses = await db.FinancialEntries
                    .Include(entry => entry.ExpenseContributors)
                    .Where(entry => entry.GameId == gameId
                        && entry.EntryType == FinancialEntryType.Expense
                        && entry.UsesGameDefaultContributors
                        && !reversedIds.Contains(entry.Id))
                    .ToArrayAsync(token);
                if (orderedDefaultIds.Length == 0 && linkedExpenses.Length > 0)
                    throw new ExpenseValidationException(
                        "Default contributors cannot be cleared while expenses use the game defaults.");

                var participantOrder = await db.GameParticipants.AsNoTracking()
                    .Where(participant => participant.GameId == gameId)
                    .OrderBy(participant => participant.JoinOrder)
                    .Select(participant => new ExpenseParticipantOrder(
                        participant.Id,
                        participant.JoinOrder))
                    .ToArrayAsync(token);
                foreach (var expenseEntry in linkedExpenses)
                {
                    var allocations = ExpenseAllocation.Allocate(
                        checked(decimal.ToInt64(expenseEntry.MinorUnitAmount)),
                        expenseEntry.ParticipantId,
                        orderedDefaultIds,
                        participantOrder);
                    var allocationByParticipant = allocations.ToDictionary(item => item.ParticipantId);
                    foreach (var existing in expenseEntry.ExpenseContributors.ToArray())
                    {
                        if (!allocationByParticipant.TryGetValue(existing.ParticipantId, out var allocation))
                        {
                            db.ExpenseContributors.Remove(existing);
                            continue;
                        }
                        existing.ShareMinorUnits = allocation.MinorUnits;
                        allocationByParticipant.Remove(existing.ParticipantId);
                    }
                    foreach (var allocation in allocationByParticipant.Values)
                    {
                        db.ExpenseContributors.Add(new ExpenseContributorEntity
                        {
                            FinancialEntryId = expenseEntry.Id,
                            GameId = gameId,
                            ParticipantId = allocation.ParticipantId,
                            ShareMinorUnits = allocation.MinorUnits,
                        });
                    }
                }

                var oldDefaults = await db.GameExpenseDefaultContributors
                    .Where(item => item.GameId == gameId)
                    .ToArrayAsync(token);
                var requestedSet = orderedDefaultIds.ToHashSet();
                foreach (var oldDefault in oldDefaults)
                {
                    if (!requestedSet.Remove(oldDefault.ParticipantId))
                        db.GameExpenseDefaultContributors.Remove(oldDefault);
                }
                foreach (var participantId in requestedSet)
                    db.GameExpenseDefaultContributors.Add(new GameExpenseDefaultContributorEntity
                    {
                        GameId = gameId,
                        ParticipantId = participantId,
                    });

                return new ExpenseDefaultsReceipt(
                    version,
                    orderedDefaultIds,
                    linkedExpenses.Length);
            },
            cancellationToken);
    }

    private async Task<Guid[]> ReadDefaultContributorIdsAsync(
        Guid gameId,
        CancellationToken cancellationToken) =>
        await db.GameExpenseDefaultContributors.AsNoTracking()
            .Where(item => item.GameId == gameId)
            .Join(
                db.GameParticipants.AsNoTracking(),
                item => new { item.GameId, item.ParticipantId },
                participant => new { participant.GameId, ParticipantId = participant.Id },
                (item, participant) => new { participant.Id, participant.JoinOrder })
            .OrderBy(item => item.JoinOrder)
            .Select(item => item.Id)
            .ToArrayAsync(cancellationToken);
}
