using WalletSurvivalManagement.Web.Models;

namespace WalletSurvivalManagement.Web.Services;

public sealed record PagedResult<T>(IReadOnlyList<T> Items, int TotalCount, int PageNumber, int PageSize);

public sealed record BudgetSummary(Budget Budget, long SpentInCents, long RemainingInCents, decimal UsagePercentage)
{
    public long OverBudgetInCents { get; init; }
}

public sealed record SurvivalEstimate(
    bool IsAvailable,
    decimal? AverageDailyExpenseInCents,
    decimal? EstimatedSurvivalDays,
    string Message,
    int ObservationDays);

public sealed record DashboardSnapshot(
    DateTime PeriodStart,
    DateTime PeriodEnd,
    long TotalBalanceInCents,
    long TotalIncomeInCents,
    long TotalExpensesInCents,
    int WalletCount,
    long SavingsContributedInCents,
    long SavingsTargetInCents,
    decimal? SavingsProgressPercentage,
    IReadOnlyList<Models.Wallet> Wallets,
    IReadOnlyList<BudgetSummary> ActiveBudgets,
    IReadOnlyList<SavingsGoalProgress> SavingsGoals,
    IReadOnlyList<Models.Transaction> RecentTransactions,
    SurvivalEstimate? SurvivalEstimate,
    string? SurvivalMessage);

public sealed record SavingsGoalProgress(
    SavingsGoal SavingsGoal,
    long ContributedInCents,
    long RemainingInCents,
    decimal ProgressPercentage);
