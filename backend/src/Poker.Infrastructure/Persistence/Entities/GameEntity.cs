namespace Poker.Infrastructure.Persistence.Entities;

public enum GameState
{
    Active = 0,
    Finalized = 1,
    Archived = 2,
}

public sealed class GameEntity
{
    public Guid Id { get; set; }
    public Guid GroupId { get; set; }
    public string CurrencyCode { get; set; } = "USD";
    public string TimeZoneId { get; set; } = "UTC";
    public GameState State { get; set; }
    public decimal BuyInAmount { get; set; }
    public int? BuyInCapHalves { get; set; }
    public long PointsPerBuyIn { get; set; }
    public DateTimeOffset StartedAt { get; set; }
    public DateTimeOffset? EndedAt { get; set; }
    public GameState? ArchivedFromState { get; set; }
    public long RowVersion { get; set; } = 1;
    public PokerGroupEntity Group { get; set; } = null!;
}
