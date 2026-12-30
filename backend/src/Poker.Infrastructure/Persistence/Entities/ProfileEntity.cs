namespace Poker.Infrastructure.Persistence.Entities;

public sealed class ProfileEntity
{
    public Guid Id { get; set; }
    public Guid GroupId { get; set; }
    public Guid? AccountId { get; set; }
    public string DisplayName { get; set; } = "";
    public string? ProtectedClaimContact { get; set; }
    public long Version { get; set; } = 1;
    public PokerGroupEntity Group { get; set; } = null!;
    public UserAccountEntity? Account { get; set; }
}
