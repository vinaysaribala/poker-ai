using Poker.Application.Authorization;
using Poker.Application.Games;

namespace Poker.Application.Financial;

public sealed record ReversalRequest(
    Guid ParticipantId,
    Guid OriginalEntryId,
    long ExpectedVersion,
    string Reason);

public sealed record ReversalReceipt(
    Guid OriginalEntryId,
    IReadOnlyList<Guid> ReversalEntryIds,
    string Reason,
    long Version);

public sealed record ReversalRecord(
    Guid OriginalEntryId,
    Guid ReversalEntryId,
    string OriginalEntryType,
    string Reason,
    Guid ActorAccountId,
    DateTimeOffset RecordedAt);

public sealed record ReversibleEntry(
    Guid EntryId,
    Guid ParticipantId,
    string EntryType,
    long PointQuantity,
    decimal MinorUnitAmount,
    bool HasHalfMinorUnit,
    DateTimeOffset RecordedAt,
    bool CanReverse);

public sealed record ReversalLedger(
    long Version,
    bool CanReverse,
    IReadOnlyList<ReversibleEntry> Entries,
    IReadOnlyList<ReversalRecord> Reversals);

public interface IReversals
{
    Task<ReversalLedger?> ReadReversalsAsync(
        ActorIdentity actor,
        Guid groupId,
        Guid gameId,
        CancellationToken cancellationToken);

    Task<FinancialCommandResult<ReversalReceipt>> ReverseAsync(
        ActorIdentity actor,
        Guid groupId,
        Guid gameId,
        ReversalRequest request,
        string key,
        string correlation,
        CancellationToken cancellationToken);
}
