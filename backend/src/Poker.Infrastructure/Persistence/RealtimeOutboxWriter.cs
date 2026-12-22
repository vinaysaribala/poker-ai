using Poker.Infrastructure.Persistence.Entities;

namespace Poker.Infrastructure.Persistence;

internal static class RealtimeOutboxWriter
{
    public static bool TryRecord(
        PokerDbContext db,
        PokerGroupEntity group,
        string resourceType,
        Guid? resourceId,
        long resourceVersion)
    {
        if (group.RealtimeVersion == long.MaxValue)
        {
            return false;
        }

        group.RealtimeVersion++;
        db.RealtimeOutbox.Add(new RealtimeOutboxEntity
        {
            Id = Guid.NewGuid(),
            GroupId = group.Id,
            ResourceType = resourceType,
            ResourceId = resourceId,
            GroupVersion = group.RealtimeVersion,
            ResourceVersion = resourceVersion,
            CreatedAt = DateTimeOffset.UtcNow,
        });
        return true;
    }
}
