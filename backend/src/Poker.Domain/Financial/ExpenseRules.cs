using System.Globalization;

namespace Poker.Domain.Financial;

public sealed class ExpenseValidationException(string message) : Exception(message);

public sealed record ValidatedExpense(
    long MinorUnits,
    string Amount,
    string CurrencyCode,
    string Description,
    string? Category,
    string? Note,
    IReadOnlyList<Guid> ContributorParticipantIds);

public static class ExpenseRules
{
    public const int MaxDescriptionLength = 200;
    public const int MaxCategoryLength = 64;
    public const int MaxNoteLength = 500;
    public const decimal MaxAmount = 1_000_000m;

    public static IReadOnlyList<Guid> NormalizeContributorIds(
        Guid payerParticipantId,
        IReadOnlyList<Guid>? contributorParticipantIds)
    {
        if (payerParticipantId == Guid.Empty || contributorParticipantIds is null)
            throw new ExpenseValidationException("Select a payer and expense contributors.");

        if (contributorParticipantIds.Any(id => id == Guid.Empty)
            || contributorParticipantIds.Distinct().Count() != contributorParticipantIds.Count)
        {
            throw new ExpenseValidationException("Expense contributors must be valid and unique.");
        }

        return contributorParticipantIds.Contains(payerParticipantId)
            ? contributorParticipantIds.ToArray()
            : contributorParticipantIds.Append(payerParticipantId).ToArray();
    }

    public static ValidatedExpense Validate(
        string? amount,
        string currencyCode,
        string? description,
        string? category,
        string? note,
        Guid payerParticipantId,
        IReadOnlyList<Guid>? contributorParticipantIds)
    {
        var contributors = NormalizeContributorIds(payerParticipantId, contributorParticipantIds);

        var normalizedDescription = description?.Trim();
        if (string.IsNullOrEmpty(normalizedDescription)
            || normalizedDescription.Contains('\0')
            || normalizedDescription.Length > MaxDescriptionLength)
        {
            throw new ExpenseValidationException(
                $"Description is required, must not contain unsupported characters and must be at most {MaxDescriptionLength} characters.");
        }

        var normalizedCategory = NormalizeOptionalText(category, MaxCategoryLength, "Category");
        var normalizedNote = NormalizeOptionalText(note, MaxNoteLength, "Note");
        var currencyScale = CurrencyScale(currencyCode);

        if (string.IsNullOrWhiteSpace(amount)
            || amount.Length > 32
            || amount.Any(character => !char.IsAsciiDigit(character) && character != '.')
            || amount.Count(character => character == '.') > 1
            || amount.StartsWith('.') || amount.EndsWith('.')
            || !decimal.TryParse(
                amount,
                NumberStyles.AllowDecimalPoint,
                CultureInfo.InvariantCulture,
                out var parsedAmount))
        {
            throw new ExpenseValidationException("Enter a valid positive expense amount.");
        }

        var decimalScale = (decimal.GetBits(parsedAmount)[3] >> 16) & 0x7f;
        if (parsedAmount <= 0m || parsedAmount > MaxAmount)
            throw new ExpenseValidationException("Expense amount must not exceed 1,000,000 currency units.");
        if (decimalScale > currencyScale)
            throw new ExpenseValidationException($"Expense amounts support at most {currencyScale} decimal places.");

        long minorUnits;
        try
        {
            minorUnits = SettlementMoney.ToMinorUnits(parsedAmount, currencyScale);
        }
        catch (ArgumentException)
        {
            throw new ExpenseValidationException($"Expense amounts support at most {currencyScale} decimal places.");
        }
        catch (OverflowException)
        {
            throw new ExpenseValidationException("Expense amount exceeds the supported numeric range.");
        }

        return new ValidatedExpense(
            minorUnits,
            FormatMinorUnits(minorUnits, currencyCode),
            currencyCode,
            normalizedDescription,
            normalizedCategory,
            normalizedNote,
            contributors);
    }

    public static int CurrencyScale(string currencyCode) => currencyCode switch
    {
        "USD" or "INR" => 2,
        _ => throw new ExpenseValidationException("This game currency is not supported for expenses."),
    };

    public static string FormatMinorUnits(long minorUnits, string currencyCode)
    {
        var scale = CurrencyScale(currencyCode);
        var factor = scale switch
        {
            0 => 1m,
            1 => 10m,
            2 => 100m,
            3 => 1_000m,
            _ => throw new ExpenseValidationException("This game currency is not supported for expenses."),
        };
        return (minorUnits / factor).ToString($"F{scale}", CultureInfo.InvariantCulture);
    }

    private static string? NormalizeOptionalText(string? value, int maxLength, string field)
    {
        var normalized = value?.Trim();
        if (string.IsNullOrEmpty(normalized))
            return null;
        if (normalized.Contains('\0') || normalized.Length > maxLength)
            throw new ExpenseValidationException(
                $"{field} must not contain unsupported characters and must be at most {maxLength} characters.");
        return normalized;
    }
}
