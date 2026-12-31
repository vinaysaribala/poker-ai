namespace Poker.Infrastructure.Persistence.Entities;

public sealed class FinancialCommandEntity
{
    public Guid Id { get; set; }
    public Guid GroupId { get; set; }
    public Guid GameId { get; set; }
    public Guid ActorAccountId { get; set; }
    public string IdempotencyKey { get; set; } = "";
    public string Fingerprint { get; set; } = "";
    public string ResultJson { get; set; } = "";
    public string? AutoAdjustmentResultJson { get; set; }
    public long ResultVersion { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
}
