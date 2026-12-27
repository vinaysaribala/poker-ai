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

        if (!Allowed(GroupOperation.ReadGroupData))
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
            })
            .ToArrayAsync(cancellationToken);
        var contributorsByEntry = contributors
            .GroupBy(contributor => contributor.FinancialEntryId)
            .ToDictionary(
                group => group.Key,
                group => (IReadOnlyList<Guid>)group.Select(contributor => contributor.ParticipantId).ToArray());
        var expenseItems = entries.Select(entry =>
        {
            if (string.IsNullOrWhiteSpace(entry.ExpenseDescription)
                || !contributorsByEntry.TryGetValue(entry.Id, out var expenseContributors)
                || expenseContributors.Count(id => id == entry.ParticipantId) != 1)
            {
                throw new InvalidOperationException("The stored expense has invalid contributor or description data.");
            }
            return new ExpenseItem(
                entry.Id,
                entry.ParticipantId,
                entry.ExpenseDescription,
                entry.ExpenseCategory,
                entry.ExpenseNote,
                ExpenseRules.FormatMinorUnits(checked(decimal.ToInt64(entry.MinorUnitAmount)), game.CurrencyCode),
                game.CurrencyCode,
                expenseContributors,
                entry.RecordedAt);
        }).ToArray();

        var ledger = new ExpenseLedger(
            game.RowVersion,
            game.State == GameState.Active && Allowed(GroupOperation.ManageExpenses),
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

        var contributorIds = ExpenseRules.NormalizeContributorIds(
            request.PayerParticipantId,
            request.ContributorParticipantIds);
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
            async (_, token) => await db.GameParticipants.AsNoTracking()
                .Where(participant => participant.GameId == gameId
                    && participant.GroupId == groupId
                    && contributorIds.Contains(participant.Id))
                .Select(participant => participant.Id)
                .CountAsync(token) == contributorIds.Count,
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
                    contributorIds);

                var participantOrder = await db.GameParticipants.AsNoTracking()
                    .Where(participant => participant.GameId == gameId
                        && contributorIds.Contains(participant.Id))
                    .OrderBy(participant => participant.JoinOrder)
                    .Select(participant => participant.Id)
                    .ToArrayAsync(token);
                if (participantOrder.Length != contributorIds.Count)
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
                    ActorAccountId = accountId,
                    RecordedAt = DateTimeOffset.UtcNow,
                    CorrelationId = correlation,
                };
                foreach (var participantId in participantOrder)
                {
                    entry.ExpenseContributors.Add(new ExpenseContributorEntity
                    {
                        FinancialEntryId = entry.Id,
                        GameId = gameId,
                        ParticipantId = participantId,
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
}
