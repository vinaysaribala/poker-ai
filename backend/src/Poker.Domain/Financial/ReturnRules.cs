using System.Globalization;
using System.Numerics;

namespace Poker.Domain.Financial;

public readonly record struct ReturnConversion(long Points, string BuyInUnits, bool IsApproximate);

public static class ReturnRules
{
    public const long MaxReturnedPoints = 100_000_000_000;
    private const long MaxPointsPerBuyIn = 1_000_000;

    public static ReturnConversion Resolve(
        long? points,
        string? buyInUnits,
        long pointsPerBuyIn,
        long previouslyReturnedPoints)
    {
        ValidateRatio(pointsPerBuyIn);
        if (points.HasValue == (buyInUnits is not null))
            throw new ReturnValidationException("Supply either whole points or buy-in units.");

        var exactPoints = points ?? ConvertBuyInUnits(buyInUnits!, pointsPerBuyIn);
        if (exactPoints < 0 || exactPoints > MaxReturnedPoints
            || previouslyReturnedPoints < 0 || previouslyReturnedPoints > MaxReturnedPoints
            || exactPoints > MaxReturnedPoints - previouslyReturnedPoints)
            throw new ReturnValidationException("Returned points cannot exceed 100,000,000,000 per player.");

        var scaled = checked(exactPoints * 10_000);
        var scaledUnits = scaled / pointsPerBuyIn;
        var whole = scaledUnits / 10_000;
        var fraction = (scaledUnits % 10_000).ToString("D4", CultureInfo.InvariantCulture).TrimEnd('0');
        var units = fraction.Length == 0
            ? whole.ToString(CultureInfo.InvariantCulture)
            : $"{whole.ToString(CultureInfo.InvariantCulture)}.{fraction}";

        return new ReturnConversion(
            exactPoints,
            units,
            scaled % pointsPerBuyIn != 0);
    }

    private static long ConvertBuyInUnits(string units, long pointsPerBuyIn)
    {
        var value = units.Trim();
        if (value.Length is 0 or > 64)
            throw new ReturnValidationException("Enter buy-in units that convert exactly to whole points.");

        var separator = value.IndexOf('.');
        var whole = separator < 0 ? value : value[..separator];
        var fraction = separator < 0 ? "" : value[(separator + 1)..];
        if (whole.Length == 0 || (whole.Length > 1 && whole[0] == '0')
            || (separator >= 0 && fraction.Length == 0)
            || value.LastIndexOf('.') != separator
            || !whole.All(char.IsAsciiDigit)
            || !fraction.All(char.IsAsciiDigit)
            || (separator >= 0 && fraction.Length > 63))
            throw new ReturnValidationException("Enter buy-in units that convert exactly to whole points.");

        if (!BigInteger.TryParse(whole + fraction, NumberStyles.None, CultureInfo.InvariantCulture, out var numerator))
            throw new ReturnValidationException("Enter buy-in units that convert exactly to whole points.");

        var denominator = BigInteger.Pow(10, fraction.Length);
        var pointsNumerator = numerator * pointsPerBuyIn;
        if (pointsNumerator % denominator != BigInteger.Zero)
            throw new ReturnValidationException("This buy-in amount produces fractional points. Enter whole points.");

        var points = pointsNumerator / denominator;
        if (points > MaxReturnedPoints)
            throw new ReturnValidationException("Returned points cannot exceed 100,000,000,000 per player.");
        return (long)points;
    }

    private static void ValidateRatio(long pointsPerBuyIn)
    {
        if (pointsPerBuyIn is <= 0 or > MaxPointsPerBuyIn || pointsPerBuyIn % 2 != 0)
            throw new ReturnValidationException("Points per buy-in must be positive, even and at most 1,000,000.");
    }
}

public sealed class ReturnValidationException(string message) : Exception(message);
