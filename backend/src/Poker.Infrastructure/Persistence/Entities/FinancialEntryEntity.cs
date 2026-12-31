namespace Poker.Infrastructure.Persistence.Entities;

public enum FinancialEntryType
{
    BuyIn = 0,
    Return = 1,
    Expense = 2,
    Adjustment = 3,
    Reversal = 4,
}

public enum ReturnPurpose
{
    EarlyDeparture = 1,
    Other = 2,
}

public enum AdjustmentLinkage
{
    Independent = 1,
    ReturnLinked = 2,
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
    public ReturnPurpose? ReturnPurpose { get; set; }
    public AdjustmentLinkage? AdjustmentLinkage { get; set; }
    public string? AdjustmentReason { get; set; }
    public string? ExpenseDescription { get; set; }
    public string? ExpenseCategory { get; set; }
    public string? ExpenseNote { get; set; }
    public bool UsesGameDefaultContributors { get; set; }
    public string IdempotencyKey { get; set; } = "";
    public Guid? FinancialCommandId { get; set; }
    public string CorrelationId { get; set; } = "";
    public Guid ActorAccountId { get; set; }
    public DateTimeOffset RecordedAt { get; set; }
    public GameEntity Game { get; set; } = null!;
    public GameParticipantEntity Participant { get; set; } = null!;
    public UserAccountEntity ActorAccount { get; set; } = null!;
    public ICollection<ExpenseContributorEntity> ExpenseContributors { get; set; } = [];
}
