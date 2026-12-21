using Poker.Domain.Authorization;

namespace Poker.Infrastructure.Persistence.Entities;

public sealed class PokerGroupEntity
{
    public Guid Id { get; set; }
    public string Name { get; set; } = "";
    public string CurrencyCode { get; set; } = "USD";
    public string TimeZoneId { get; set; } = "UTC";
    public PlayerEntryMode PlayerEntryMode { get; set; } = PlayerEntryMode.OrganizerOnly;
    public bool IsArchived { get; set; }
    public long OwnerVersion { get; set; } = 1;
    public DateTimeOffset CreatedAt { get; set; }
}
