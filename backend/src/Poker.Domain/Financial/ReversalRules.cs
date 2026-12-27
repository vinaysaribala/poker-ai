namespace Poker.Domain.Financial;

public sealed class ReversalValidationException(string message) : Exception(message);

public static class ReversalRules
{
    public static void ValidateReason(string reason)
    {
        if (string.IsNullOrWhiteSpace(reason) || reason.Trim().Length > 500)
            throw new ReversalValidationException("Enter a reversal reason between 1 and 500 characters.");
    }
}
