using System.Globalization;

namespace Poker.Domain.Financial;

public sealed class BuyInValidationException(string message) : Exception(message);

public readonly record struct Purchase(long Points, long HalfMinorUnits)
{
    public string Amount => (HalfMinorUnits / 200m).ToString("0.00#", CultureInfo.InvariantCulture);
}

public static class BuyInRules
{
    public const int MaxPlayerHalves = 200_000;

    public static long Price(string? amount, long ratio, int? cap)
    {
        if (ratio is <= 0 or > 1_000_000 || ratio % 2 != 0)
            throw new BuyInValidationException("Points per buy-in must be positive, even and at most 1,000,000.");
        if (cap is <= 0 or > MaxPlayerHalves)
            throw new BuyInValidationException("The cap must be between 0.5 and 100,000 buy-ins.");
        if (string.IsNullOrEmpty(amount) || amount.Length > 9
            || amount.Any(c => !char.IsAsciiDigit(c) && c != '.')
            || (amount.Contains('.') && amount.Length - amount.IndexOf('.') is not (2 or 3))
            || !decimal.TryParse(amount, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var value)
            || value is < 0.01m or > 100_000m)
            throw new BuyInValidationException("Enter 0.01 to 100,000 with at most two decimal places.");
        return SettlementMoney.ToMinorUnits(value, 2);
    }

    public static Purchase Calculate(int halves, long priceMinorUnits, long ratio, long issuedPoints, int? cap)
    {
        if (halves is < 1 or > 2_000)
            throw new BuyInValidationException("Enter 0.5 to 1,000 buy-ins in half increments.");
        if (priceMinorUnits is < 1 or > 10_000_000 || ratio is <= 0 or > 1_000_000 || ratio % 2 != 0
            || cap is <= 0 or > MaxPlayerHalves || issuedPoints < 0 || issuedPoints % (ratio / 2) != 0)
            throw new BuyInValidationException("Invalid game ratio, price, limit or existing issuance.");
        if (issuedPoints / (ratio / 2) > (cap ?? MaxPlayerHalves) - halves)
            throw new BuyInValidationException("This purchase exceeds the remaining player buy-in limit.");
        return new Purchase(checked(halves * (ratio / 2)), checked(halves * priceMinorUnits));
    }
}
