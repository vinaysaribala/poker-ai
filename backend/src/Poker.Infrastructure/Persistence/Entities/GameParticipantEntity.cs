namespace Poker.Infrastructure.Persistence.Entities;

public sealed class GameParticipantEntity
{
    public Guid Id { get; set; }
    public Guid GameId { get; set; }
    public Guid ProfileId { get; set; }
    public Guid GroupId { get; set; }
    public int JoinOrder { get; set; }
    public bool IsHost { get; set; }
    public GameEntity Game { get; set; } = null!;
    public ProfileEntity Profile { get; set; } = null!;
}
