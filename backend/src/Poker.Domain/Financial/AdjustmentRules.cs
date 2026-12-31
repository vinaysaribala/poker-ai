namespace Poker.Domain.Financial;

public sealed class AdjustmentValidationException(string message) : Exception(message);

public static class AdjustmentRules
{
    public static long Resolve(long discrepancy, long currentResult, long returned, long activeAdjustments, long points)
    {
        if (points <= 0)
            throw new AdjustmentValidationException("Enter a positive whole-point quantity.");
        if (discrepancy == 0)
            throw new AdjustmentValidationException("There is no remaining discrepancy.");
        if (discrepancy > 0)
        {
            if (currentResult >= 0 || points > discrepancy || points > -currentResult
                || (decimal)returned + activeAdjustments + points < 0)
                throw new AdjustmentValidationException("Credits cannot exceed the shortage or the player's remaining loss.");
            return points;
        }

        if (currentResult <= 0 || points > -discrepancy || points > currentResult
            || points > returned + activeAdjustments)
            throw new AdjustmentValidationException("Deductions cannot exceed the excess or the player's remaining gain.");
        return -points;
    }

    public static void ValidateReason(string? reason)
    {
        if (string.IsNullOrWhiteSpace(reason) || reason.Trim().Length > 500)
            throw new AdjustmentValidationException("Enter an adjustment reason between 1 and 500 characters.");
    }
}
