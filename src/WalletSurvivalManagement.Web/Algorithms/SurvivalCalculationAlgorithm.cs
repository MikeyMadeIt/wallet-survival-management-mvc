namespace WalletSurvivalManagement.Web.Algorithms;

public sealed record SurvivalCalculationResult(
    bool IsAvailable,
    decimal? AverageDailyExpenseInCents,
    decimal? EstimatedSurvivalDays,
    string Message,
    int ObservationDays);

/// <summary>Uses O(1) decimal arithmetic; the estimate depends on the caller's explicitly supplied observation period.</summary>
public sealed class SurvivalCalculationAlgorithm
{
    public SurvivalCalculationResult Calculate(long availableBalanceInCents, long totalExpensesInCents, int observationDays)
    {
        if (availableBalanceInCents < 0 || totalExpensesInCents < 0)
            return Unavailable("Balance and expenses cannot be negative.", observationDays);
        if (observationDays <= 0)
            return Unavailable("A positive observation period is required.", observationDays);
        if (totalExpensesInCents == 0)
            return Unavailable("No recorded expenses are available for this observation period.", observationDays);

        var averageDailyExpense = (decimal)totalExpensesInCents / observationDays;
        var days = (decimal)availableBalanceInCents / averageDailyExpense;
        return new(true, averageDailyExpense, days,
            "Estimate based on recorded expenses during the selected observation period; future spending may differ.", observationDays);
    }

    private static SurvivalCalculationResult Unavailable(string message, int days) => new(false, null, null, message, days);
}
