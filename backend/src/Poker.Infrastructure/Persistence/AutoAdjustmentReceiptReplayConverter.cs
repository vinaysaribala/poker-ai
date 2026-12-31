using System.Text.Json;
using System.Text.Json.Serialization;
using Poker.Application.Financial;

namespace Poker.Infrastructure.Persistence;

internal sealed class AutoAdjustmentReceiptReplayConverter : JsonConverter<AutoAdjustmentReceipt>
{
    private sealed record StoredLine(
        Guid EntryId, Guid ParticipantId, long SignedPoints, string Linkage,
        Guid? ReturnEntryId, DateTimeOffset RecordedAt);

    private sealed record StoredReceipt(
        long Version, string SharedReason, Guid ActorAccountId, IReadOnlyList<StoredLine> Adjustments);

    public override AutoAdjustmentReceipt Read(
        ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        using var document = JsonDocument.ParseValue(ref reader);
        var root = document.RootElement;
        if (!root.TryGetProperty(nameof(StoredReceipt.SharedReason), out _))
            return root.Deserialize<AutoAdjustmentReceipt>()
                ?? throw new JsonException("Invalid stored automatic adjustment receipt.");

        var stored = root.Deserialize<StoredReceipt>()
            ?? throw new JsonException("Invalid stored automatic adjustment receipt.");
        if (stored.SharedReason is null || stored.Adjustments is null)
            throw new JsonException("Invalid stored automatic adjustment receipt.");
        return new AutoAdjustmentReceipt(stored.Version, stored.Adjustments.Select(line =>
            new AdjustmentReceipt(line.EntryId, line.ParticipantId, line.SignedPoints,
                stored.SharedReason, line.Linkage, line.ReturnEntryId, stored.ActorAccountId,
                line.RecordedAt, stored.Version)).ToArray());
    }

    public override void Write(
        Utf8JsonWriter writer, AutoAdjustmentReceipt value, JsonSerializerOptions options)
    {
        var first = value.Adjustments.FirstOrDefault()
            ?? throw new InvalidOperationException("An automatic adjustment receipt must contain entries.");
        if (value.Adjustments.Any(line => line.Reason != first.Reason
            || line.ActorAccountId != first.ActorAccountId || line.Version != value.Version))
            throw new InvalidOperationException("Automatic adjustment receipt metadata is inconsistent.");
        var stored = new StoredReceipt(value.Version, first.Reason, first.ActorAccountId,
            value.Adjustments.Select(line => new StoredLine(line.EntryId, line.ParticipantId,
                line.SignedPoints, line.Linkage, line.ReturnEntryId, line.RecordedAt)).ToArray());
        JsonSerializer.Serialize(writer, stored);
    }
}
