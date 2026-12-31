using System.Numerics;

namespace Poker.Domain.Financial;

public readonly record struct AutoAdjustmentInput(Guid ParticipantId, long CorrectedPoints);

public readonly record struct AutoAdjustmentResult(Guid ParticipantId, long SignedPoints, long ProjectedPoints);

public static class AutoAdjustment
{
    public static IReadOnlyList<AutoAdjustmentResult> Calculate(
        IReadOnlyList<AutoAdjustmentInput> participants, long discrepancy)
    {
        ArgumentNullException.ThrowIfNull(participants);
        if (participants.Count < 2 || participants.Any(item => item.ParticipantId == Guid.Empty)
            || participants.Select(item => item.ParticipantId).Distinct().Count() != participants.Count)
            throw new AdjustmentValidationException("At least two distinct participants are required.");

        var total = participants.Aggregate(BigInteger.Zero, (sum, item) => sum + item.CorrectedPoints);
        if (total != -(BigInteger)discrepancy)
            throw new AdjustmentValidationException("The discrepancy does not match the corrected results.");

        var magnitude = BigInteger.Abs((BigInteger)discrepancy);
        var eligible = Enumerable.Range(0, participants.Count)
            .Where(index => discrepancy < 0
                ? participants[index].CorrectedPoints > 0
                : discrepancy > 0 && participants[index].CorrectedPoints < 0)
            .ToArray();
        var weight = eligible.Aggregate(BigInteger.Zero,
            (sum, index) => sum + BigInteger.Abs((BigInteger)participants[index].CorrectedPoints));
        if (magnitude > weight)
            throw new AdjustmentValidationException("The discrepancy exceeds the eligible balances.");

        var shares = new BigInteger[participants.Count];
        if (!magnitude.IsZero)
        {
            var remainders = new BigInteger[participants.Count];
            var allocated = BigInteger.Zero;
            foreach (var index in eligible)
            {
                shares[index] = BigInteger.DivRem(
                    magnitude * BigInteger.Abs((BigInteger)participants[index].CorrectedPoints),
                    weight, out remainders[index]);
                allocated += shares[index];
            }
            var remaining = checked((int)(magnitude - allocated));
            foreach (var index in eligible.OrderByDescending(index => remainders[index])
                .ThenBy(index => index).Take(remaining))
                shares[index]++;
        }

        return participants.Select((item, index) =>
        {
            var signed = discrepancy < 0 ? -shares[index] : shares[index];
            return new AutoAdjustmentResult(item.ParticipantId, checked((long)signed),
                checked((long)(item.CorrectedPoints + signed)));
        }).ToArray();
    }
}
