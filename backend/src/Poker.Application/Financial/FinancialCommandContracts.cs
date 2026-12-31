using Poker.Application.Authorization;
using Poker.Domain.Authorization;

namespace Poker.Application.Financial;

public enum FinancialCommandStatus
{
    Succeeded,
    NotFound,
    Forbidden,
    Conflict,
    StaleUncommitted,
}

public sealed record FinancialCommandScope(
    ActorIdentity Actor,
    Guid GroupId,
    Guid GameId,
    GroupOperation Operation,
    string CommandType,
    string IdempotencyKey,
    long ExpectedVersion,
    string CorrelationId);

public sealed record FinancialCommandResult<T>(
    FinancialCommandStatus Status,
    T? Value = default);

public interface IFinancialCommandTransaction
{
    // Use a fresh context. Both callbacks are trusted server-side code.
    // Authorization must check every resource on replay; apply stages ledger
    // entries without saving or publishing. Contracts must be stable/versioned.
    Task<FinancialCommandResult<TResult>> ExecuteAsync<TRequest, TResult>(
        FinancialCommandScope scope,
        TRequest request,
        Func<Guid, CancellationToken, Task<bool>> authorizeResource,
        Func<Guid, long, CancellationToken, Task<TResult>> apply,
        CancellationToken cancellationToken);
}
