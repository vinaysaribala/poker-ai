using Poker.Application.Authorization;
using Poker.Application.Games;
using System.Text.Json.Serialization;

namespace Poker.Application.Financial;

public sealed record ReturnRequest(
    Guid ParticipantId,
    long? Points,
    string? BuyInUnits,
    long ExpectedVersion,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Purpose = null);

public sealed record ReturnReceipt(
    Guid EntryId,
    Guid ParticipantId,
    long Points,
    string BuyInUnits,
    bool IsApproximate,
    DateTimeOffset RecordedAt,
    long Version);

public sealed record ReturnTotal(
    Guid ParticipantId,
    bool HasRecordedReturn,
    long Points,
    string BuyInUnits,
    bool IsApproximate);

public sealed record ReturnLedger(
    long Version,
    bool CanRecord,
    IReadOnlyList<ReturnTotal> Totals);

public interface IReturns
{
    Task<ReturnLedger?> ReadReturnsAsync(
        ActorIdentity actor,
        Guid groupId,
        Guid gameId,
        CancellationToken cancellationToken);

    Task<FinancialCommandResult<ReturnReceipt>> RecordReturnAsync(
        ActorIdentity actor,
        Guid groupId,
        Guid gameId,
        ReturnRequest request,
        string key,
        string correlation,
        CancellationToken cancellationToken);
}
