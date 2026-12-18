namespace Poker.Infrastructure.Persistence.Entities;

public enum MembershipRole
{
    Player = 0,
    Organizer = 1,
    Owner = 2,
}

public sealed class MembershipEntity
{
    public Guid Id { get; set; }
    public Guid GroupId { get; set; }
    public Guid AccountId { get; set; }
    public MembershipRole Role { get; set; }
    public PokerGroupEntity Group { get; set; } = null!;
    public UserAccountEntity Account { get; set; } = null!;
}
