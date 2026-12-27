using Poker.Application.Authorization;

namespace Poker.Application.Financial;

public sealed record ExpenseRequest(
    string Amount,
    string Description,
    string? Category,
    string? Note,
    Guid PayerParticipantId,
    IReadOnlyList<Guid>? ContributorParticipantIds,
    long ExpectedVersion);

public sealed record ExpenseReceipt(
    Guid EntryId,
    string Amount,
    string CurrencyCode,
    long Version);

public sealed record ExpenseItem(
    Guid EntryId,
    Guid PayerParticipantId,
    string Description,
    string? Category,
    string? Note,
    string Amount,
    string CurrencyCode,
    IReadOnlyList<Guid> ContributorParticipantIds,
    DateTimeOffset RecordedAt);

public sealed record ExpenseLedger(
    long Version,
    bool CanManage,
    IReadOnlyList<ExpenseItem> Expenses);

public interface IExpenses
{
    Task<ExpenseLedger?> ReadExpensesAsync(
        ActorIdentity actor,
        Guid groupId,
        Guid gameId,
        CancellationToken cancellationToken);

    Task<FinancialCommandResult<ExpenseReceipt>> RecordExpenseAsync(
        ActorIdentity actor,
        Guid groupId,
        Guid gameId,
        ExpenseRequest request,
        string key,
        string correlation,
        CancellationToken cancellationToken);
}
