namespace Poker.Infrastructure.Persistence.Entities;

public sealed class GameExpenseDefaultContributorEntity
{
    public Guid GameId { get; set; }
    public Guid ParticipantId { get; set; }
}
