using Poker.Application.Authorization;
using Poker.Application.Games;

namespace Poker.Application.Financial;

public sealed record BuyInSettings(string Amount, long PointsPerBuyIn, int? CapHalves, long ExpectedVersion);
public sealed record BuyInRequest(Guid ParticipantId, int Halves, long ExpectedVersion);
public sealed record BuyInReceipt(Guid EntryId, Guid ParticipantId, int Halves, long Points,
    string Amount, string Currency, DateTimeOffset RecordedAt, long Version);
public sealed record BuyInTotal(Guid ParticipantId, long Halves, long Points, string Amount);
public sealed record BuyInLedger(long Version, int? CapHalves, bool CanConfigure, bool CanRecord,
    IReadOnlyList<BuyInTotal> Totals);

public interface IBuyIns
{
    Task<BuyInLedger?> ReadAsync(ActorIdentity actor, Guid groupId, Guid gameId, CancellationToken ct);
    Task<GameResult<GameView>> ConfigureAsync(ActorIdentity actor, Guid groupId, Guid gameId,
        BuyInSettings settings, string correlation, CancellationToken ct);
    Task<FinancialCommandResult<BuyInReceipt>> RecordAsync(ActorIdentity actor, Guid groupId, Guid gameId,
        BuyInRequest request, string key, string correlation, CancellationToken ct);
}
