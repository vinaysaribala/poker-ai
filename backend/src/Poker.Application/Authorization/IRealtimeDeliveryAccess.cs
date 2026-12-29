namespace Poker.Application.Authorization;

public sealed record RealtimeVisibility(bool ReadGroupData, IReadOnlySet<Guid> ParticipatingGames)
{
    public bool CanReadGame(Guid gameId) => ReadGroupData || ParticipatingGames.Contains(gameId);
}

public interface IRealtimeDeliveryAccess
{
    Task<IReadOnlyDictionary<Guid, RealtimeVisibility>> ReadAsync(
        Guid groupId, Guid[] accountIds, CancellationToken cancellationToken);
}
