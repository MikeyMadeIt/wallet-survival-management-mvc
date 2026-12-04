namespace WalletSurvivalManagement.Web.Algorithms;

public sealed record BudgetCalculationResult(
    long TotalBudgetInCents,
    long TotalSpendingInCents,
    long RemainingBudgetInCents,
    decimal? UsagePercentage,
    long OverBudgetAmountInCents);

/// <summary>Calculates budget values in O(1) time and O(1) extra space.</summary>
public sealed class BudgetCalculationAlgorithm
{
    public BudgetCalculationResult Calculate(long budgetLimitInCents, long spendingInCents)
    {
        if (budgetLimitInCents < 0) throw new ArgumentOutOfRangeException(nameof(budgetLimitInCents));
        if (spendingInCents < 0) throw new ArgumentOutOfRangeException(nameof(spendingInCents));
        var remaining = (decimal)budgetLimitInCents - spendingInCents;
        var overBudget = spendingInCents > budgetLimitInCents ? spendingInCents - budgetLimitInCents : 0L;
        decimal? usage = budgetLimitInCents == 0 ? null : (decimal)spendingInCents * 100m / budgetLimitInCents;
        return new(budgetLimitInCents, spendingInCents, (long)remaining, usage, overBudget);
    }
}
