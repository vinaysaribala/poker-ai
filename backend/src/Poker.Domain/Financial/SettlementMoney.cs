using System.Numerics;

namespace Poker.Domain.Financial;

public readonly record struct SettlementBalanceInput(
    Guid ParticipantId,
    int OriginalJoinOrder,
    long CorrectedPoints,
    long ExpenseNetMinorUnits);

public readonly record struct SettlementBalance(
    Guid ParticipantId,
    int OriginalJoinOrder,
    long MinorUnits,
    bool ReceivedRemainder);

public static class SettlementMoney
{
    private const long MaxStoredMinorUnits = 9_999_999_999_999_999;

    public static long ToMinorUnits(decimal amount, int currencyScale)
    {
        var factor = currencyScale switch
        {
            0 => 1m,
            1 => 10m,
            2 => 100m,
            3 => 1000m,
            _ => throw new ArgumentOutOfRangeException(nameof(currencyScale)),
        };
        var scaled = checked(amount * factor);
        if (decimal.Truncate(scaled) != scaled)
            throw new ArgumentException("The amount exceeds the currency precision.", nameof(amount));
        if (scaled is < -MaxStoredMinorUnits or > MaxStoredMinorUnits)
            throw new OverflowException("The amount exceeds the supported minor-unit range.");
        return decimal.ToInt64(scaled);
    }

    public static IReadOnlyList<SettlementBalance> Allocate(
        IReadOnlyList<SettlementBalanceInput> participants,
        decimal buyInAmount,
        int currencyScale,
        long pointsPerBuyIn)
    {
        ArgumentNullException.ThrowIfNull(participants);
        if (buyInAmount <= 0m || buyInAmount > 100_000m)
            throw new ArgumentOutOfRangeException(nameof(buyInAmount));
        if (pointsPerBuyIn <= 0 || pointsPerBuyIn > 1_000_000 || pointsPerBuyIn % 2 != 0)
            throw new ArgumentOutOfRangeException(nameof(pointsPerBuyIn));

        var buyInMinorUnits = ToMinorUnits(buyInAmount, currencyScale);
        if (participants.Any(item => item.ParticipantId == Guid.Empty || item.OriginalJoinOrder <= 0)
            || participants.Select(item => item.ParticipantId).Distinct().Count() != participants.Count
            || participants.Select(item => item.OriginalJoinOrder).Distinct().Count() != participants.Count)
            throw new ArgumentException("Participants require distinct identities and original join orders.", nameof(participants));

        var pointTotal = BigInteger.Zero;
        var expenseTotal = BigInteger.Zero;
        foreach (var item in participants)
        {
            pointTotal += item.CorrectedPoints;
            expenseTotal += item.ExpenseNetMinorUnits;
        }
        if (!pointTotal.IsZero || !expenseTotal.IsZero)
            throw new InvalidOperationException("Points and expense balances must reconcile before conversion.");

        var floors = new BigInteger[participants.Count];
        var remainders = new BigInteger[participants.Count];
        var floorTotal = BigInteger.Zero;
        for (var index = 0; index < participants.Count; index++)
        {
            var item = participants[index];
            var numerator = (BigInteger)item.CorrectedPoints * buyInMinorUnits
                + (BigInteger)item.ExpenseNetMinorUnits * pointsPerBuyIn;
            var floor = BigInteger.DivRem(numerator, pointsPerBuyIn, out var remainder);
            if (remainder.Sign < 0)
            {
                floor--;
                remainder += pointsPerBuyIn;
            }
            floors[index] = floor;
            remainders[index] = remainder;
            floorTotal += floor;
        }

        var remaining = checked((int)-floorTotal);
        var recipients = Enumerable.Range(0, participants.Count)
            .OrderByDescending(index => remainders[index])
            .ThenBy(index => participants[index].OriginalJoinOrder)
            .Take(remaining)
            .ToHashSet();
        var result = new SettlementBalance[participants.Count];
        for (var index = 0; index < participants.Count; index++)
        {
            var awarded = recipients.Contains(index);
            var amount = floors[index] + (awarded ? BigInteger.One : BigInteger.Zero);
            if (amount < -MaxStoredMinorUnits || amount > MaxStoredMinorUnits)
                throw new OverflowException("The balance exceeds the supported minor-unit range.");
            result[index] = new SettlementBalance(
                participants[index].ParticipantId,
                participants[index].OriginalJoinOrder,
                checked((long)amount),
                awarded);
        }
        return Array.AsReadOnly(result);
    }
}
