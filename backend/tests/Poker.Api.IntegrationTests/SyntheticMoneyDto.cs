using System.Globalization;

namespace Poker.Api.IntegrationTests;

internal sealed record SyntheticMoneyDto(string CurrencyCode, string MinorUnits)
{
    public static SyntheticMoneyDto FromMinorUnits(string currencyCode, long minorUnits) =>
        new(currencyCode, minorUnits.ToString(CultureInfo.InvariantCulture));
}
