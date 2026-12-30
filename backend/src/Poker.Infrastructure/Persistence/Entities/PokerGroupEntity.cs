using Poker.Domain.Authorization;

namespace Poker.Infrastructure.Persistence.Entities;

public sealed class PokerGroupEntity
{
    public Guid Id { get; set; }
    public string Name { get; set; } = "";
    public string CurrencyCode { get; set; } = "USD";
    public string TimeZoneId { get; set; } = "UTC";
    public decimal DefaultBuyInAmount { get; set; } = 10m;
    public long DefaultPointsPerBuyIn { get; set; } = 200;
    public long SettingsVersion { get; set; } = 1;
    public PlayerEntryMode PlayerEntryMode { get; set; } = PlayerEntryMode.OrganizerOnly;
    public bool IsArchived { get; set; }
    public bool RequireEmailInvitationApproval { get; set; }
    public string? ClaimCodeHash { get; set; }
    public string? ProtectedClaimCode { get; set; }
    public long OwnerVersion { get; set; } = 1;
    public long RealtimeVersion { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
}
