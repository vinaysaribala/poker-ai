namespace Poker.Infrastructure.Persistence.Entities;

public enum FinancialEntryType
{
    BuyIn = 0,
    Return = 1,
    Expense = 2,
    Adjustment = 3,
}

public sealed class FinancialEntryEntity
{
    public Guid Id { get; set; }
    public Guid GameId { get; set; }
    public Guid ParticipantId { get; set; }
    public FinancialEntryType EntryType { get; set; }
    public decimal MinorUnitAmount { get; set; }
    public bool HasHalfMinorUnit { get; set; }
    public long PointQuantity { get; set; }
    public string IdempotencyKey { get; set; } = "";
    public Guid? FinancialCommandId { get; set; }
    public string CorrelationId { get; set; } = "";
    public Guid ActorAccountId { get; set; }
    public DateTimeOffset RecordedAt { get; set; }
    public GameEntity Game { get; set; } = null!;
    public GameParticipantEntity Participant { get; set; } = null!;
    public UserAccountEntity ActorAccount { get; set; } = null!;
}
