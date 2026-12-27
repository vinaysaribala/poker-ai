namespace Poker.Infrastructure.Persistence.Entities;

public sealed class FinancialReversalEntity
{
    public Guid GameId { get; set; }
    public Guid ParticipantId { get; set; }
    public Guid OriginalEntryId { get; set; }
    public FinancialEntryType OriginalEntryType { get; set; }
    public Guid ReversalEntryId { get; set; }
    public FinancialEntryType ReversalEntryType { get; set; } = FinancialEntryType.Reversal;
    public string Reason { get; set; } = "";
}

public sealed class ReturnAdjustmentLinkEntity
{
    public Guid GameId { get; set; }
    public Guid ReturnEntryId { get; set; }
    public FinancialEntryType ReturnEntryType { get; set; } = FinancialEntryType.Return;
    public Guid AdjustmentEntryId { get; set; }
    public FinancialEntryType AdjustmentEntryType { get; set; } = FinancialEntryType.Adjustment;
}

public enum SettlementProposalStatus
{
    Draft = 0,
    Cancelled = 1,
    Confirmed = 2,
}

public enum SettlementAllocationOrigin
{
    Custom = 0,
    Automatic = 1,
}

public sealed class SettlementProposalEntity
{
    public Guid Id { get; set; }
    public Guid GameId { get; set; }
    public long SourceGameVersion { get; set; }
    public SettlementProposalStatus Status { get; set; }
}

public sealed class SettlementInstructionEntity
{
    public Guid Id { get; set; }
    public Guid ProposalId { get; set; }
    public Guid GameId { get; set; }
    public Guid PayerParticipantId { get; set; }
    public Guid RecipientParticipantId { get; set; }
}

public sealed class SettlementAllocationEntity
{
    public Guid Id { get; set; }
    public Guid InstructionId { get; set; }
    public Guid GameId { get; set; }
    public decimal MinorUnitAmount { get; set; }
    public SettlementAllocationOrigin Origin { get; set; }
}
