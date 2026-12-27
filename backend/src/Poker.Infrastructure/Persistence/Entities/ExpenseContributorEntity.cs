namespace Poker.Infrastructure.Persistence.Entities;

public sealed class ExpenseContributorEntity
{
    public Guid FinancialEntryId { get; set; }
    public Guid GameId { get; set; }
    public Guid ParticipantId { get; set; }
    public long ShareMinorUnits { get; set; }
    public FinancialEntryEntity FinancialEntry { get; set; } = null!;
    public GameParticipantEntity Participant { get; set; } = null!;
}
