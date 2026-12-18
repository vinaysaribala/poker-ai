namespace Poker.Infrastructure.Persistence.Entities;

public sealed class ProfileEntity
{
    public Guid Id { get; set; }
    public Guid GroupId { get; set; }
    public Guid? AccountId { get; set; }
    public string DisplayName { get; set; } = "";
    public PokerGroupEntity Group { get; set; } = null!;
    public UserAccountEntity? Account { get; set; }
}
