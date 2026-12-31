using System.Security.Cryptography;
using System.Text.Json;
using Poker.Application.Authorization;
using Poker.Domain.Financial;

namespace Poker.Application.Financial;

/// <summary>Requests a manual discrepancy adjustment with explicit provenance.</summary>
public sealed record AdjustmentRequest(
    Guid ParticipantId,
    long Points,
    string Reason,
    string Linkage,
    Guid? ReturnEntryId,
    long ExpectedVersion);

/// <summary>Describes a recorded adjustment.</summary>
public sealed record AdjustmentReceipt(
    Guid EntryId,
    Guid ParticipantId,
    long SignedPoints,
    string Reason,
    string Linkage,
    Guid? ReturnEntryId,
    Guid ActorAccountId,
    DateTimeOffset RecordedAt,
    long Version);

/// <summary>Shows the poker-only results for one participant.</summary>
public sealed record AdjustmentTotal(
    Guid ParticipantId,
    bool HasReturn,
    long IssuedPoints,
    long ReturnedPoints,
    long? OriginalResult,
    long ActiveAdjustments,
    long? CorrectedResult);

/// <summary>Identifies an active return that can be linked to an adjustment.</summary>
public sealed record AdjustmentReturn(Guid EntryId, Guid ParticipantId, long Points, DateTimeOffset RecordedAt);

/// <summary>Shows an adjustment and whether it has been reversed.</summary>
public sealed record AdjustmentRecord(
    Guid EntryId,
    Guid ParticipantId,
    long SignedPoints,
    string? Reason,
    string? Linkage,
    Guid? ReturnEntryId,
    Guid ActorAccountId,
    DateTimeOffset RecordedAt,
    bool Reversed);

/// <summary>Shows the current discrepancy, results and adjustment history.</summary>
public sealed record AdjustmentLedger(
    long Version,
    bool CanAdjust,
    long? Discrepancy,
    IReadOnlyList<AdjustmentTotal> Totals,
    IReadOnlyList<AdjustmentReturn> Returns,
    IReadOnlyList<AdjustmentRecord> Adjustments);

/// <summary>Shows one proposed automatic adjustment and its projected poker result.</summary>
public sealed record AutoAdjustmentLine(Guid ParticipantId, long CurrentPoints, long SignedPoints, long ProjectedPoints);

/// <summary>Shows an uncommitted automatic adjustment preview for a specific game version.</summary>
public sealed record AutoAdjustmentPreview(long Version, long Discrepancy, IReadOnlyList<AutoAdjustmentLine> Lines);

/// <summary>Shows a preview and its actor-bound confirmation proof.</summary>
public sealed record AutoAdjustmentPreviewResponse(
    long Version, long Discrepancy, IReadOnlyList<AutoAdjustmentLine> Lines, string PreviewToken);

/// <summary>Identifies the chosen provenance for one proposed adjustment.</summary>
public sealed record AutoAdjustmentLink(Guid ParticipantId, string Linkage, Guid? ReturnEntryId);

/// <summary>Requests confirmation of a reviewed automatic adjustment preview.</summary>
public sealed record AutoAdjustmentConfirmationRequest(
    string PreviewToken, long ExpectedVersion, string Reason, IReadOnlyList<AutoAdjustmentLink> Links);

/// <summary>Describes the adjustment entries committed by one confirmation.</summary>
public sealed record AutoAdjustmentReceipt(long Version, IReadOnlyList<AdjustmentReceipt> Adjustments);

public sealed record AutoAdjustmentReview(long Version, string PreviewFingerprint);

public static class AutoAdjustmentPreviewFingerprint
{
    public static string Create(AutoAdjustmentPreview preview) =>
        Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(preview)));
}

public static class AutoAdjustmentPreviewBuilder
{
    public static AutoAdjustmentPreview Create(AdjustmentLedger ledger)
    {
        if (ledger.Discrepancy is null || ledger.Totals.Count < 2
            || ledger.Totals.Any(item => !item.HasReturn || item.CorrectedResult is null))
            throw new AdjustmentValidationException("Record an explicit return for every participant before previewing.");
        if (ledger.Totals.Any(item => (decimal)item.ReturnedPoints + item.ActiveAdjustments < 0))
            throw new AdjustmentValidationException("Resolve negative adjusted returns before previewing.");

        var inputs = ledger.Totals.Select(item =>
            new AutoAdjustmentInput(item.ParticipantId, item.CorrectedResult!.Value)).ToArray();
        var results = AutoAdjustment.Calculate(inputs, ledger.Discrepancy.Value);
        return new AutoAdjustmentPreview(ledger.Version, ledger.Discrepancy.Value,
            results.Select((item, index) => new AutoAdjustmentLine(
                item.ParticipantId, inputs[index].CorrectedPoints, item.SignedPoints, item.ProjectedPoints)).ToArray());
    }
}

public interface IAdjustments
{
    Task<AdjustmentLedger?> ReadAdjustmentsAsync(
        ActorIdentity actor, Guid groupId, Guid gameId, CancellationToken cancellationToken);

    Task<FinancialCommandResult<AdjustmentReceipt>> RecordAdjustmentAsync(
        ActorIdentity actor, Guid groupId, Guid gameId, AdjustmentRequest request,
        string key, string correlation, CancellationToken cancellationToken);

    Task<FinancialCommandResult<AutoAdjustmentReceipt>> ConfirmAutoAdjustmentAsync(
        ActorIdentity actor, Guid groupId, Guid gameId, AutoAdjustmentConfirmationRequest request,
        AutoAdjustmentReview? reviewed, string key, string correlation, CancellationToken cancellationToken);
}
