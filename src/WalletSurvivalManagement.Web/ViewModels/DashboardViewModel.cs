using WalletSurvivalManagement.Web.Models;
using WalletSurvivalManagement.Web.Services;

namespace WalletSurvivalManagement.Web.ViewModels;

public sealed class DashboardViewModel
{
    public bool IsAvailable { get; init; }
    public DateTime PeriodStart { get; init; }
    public DateTime PeriodEnd { get; init; }
    public long TotalBalanceInCents { get; init; }
    public long TotalIncomeInCents { get; init; }
    public long TotalExpensesInCents { get; init; }
    public int WalletCount { get; init; }
    public long SavingsContributedInCents { get; init; }
    public long SavingsTargetInCents { get; init; }
    public decimal? SavingsProgressPercentage { get; init; }
    public IReadOnlyList<Wallet> Wallets { get; init; } = Array.Empty<Wallet>();
    public IReadOnlyList<DashboardBudgetViewModel> ActiveBudgets { get; init; } = Array.Empty<DashboardBudgetViewModel>();
    public IReadOnlyList<DashboardSavingsGoalViewModel> SavingsGoals { get; init; } = Array.Empty<DashboardSavingsGoalViewModel>();
    public IReadOnlyList<DashboardTransactionViewModel> RecentTransactions { get; init; } = Array.Empty<DashboardTransactionViewModel>();
    public SurvivalEstimate? SurvivalEstimate { get; init; }
    public string? SurvivalMessage { get; init; }
    public string? ErrorMessage { get; init; }

    public static DashboardViewModel FromSnapshot(DashboardSnapshot snapshot) => new()
    {
        IsAvailable = true,
        PeriodStart = snapshot.PeriodStart,
        PeriodEnd = snapshot.PeriodEnd,
        TotalBalanceInCents = snapshot.TotalBalanceInCents,
        TotalIncomeInCents = snapshot.TotalIncomeInCents,
        TotalExpensesInCents = snapshot.TotalExpensesInCents,
        WalletCount = snapshot.WalletCount,
        SavingsContributedInCents = snapshot.SavingsContributedInCents,
        SavingsTargetInCents = snapshot.SavingsTargetInCents,
        SavingsProgressPercentage = snapshot.SavingsProgressPercentage,
        Wallets = snapshot.Wallets,
        ActiveBudgets = snapshot.ActiveBudgets.Select(DashboardBudgetViewModel.FromSummary).ToArray(),
        SavingsGoals = snapshot.SavingsGoals.Select(DashboardSavingsGoalViewModel.FromProgress).ToArray(),
        RecentTransactions = snapshot.RecentTransactions.Select(DashboardTransactionViewModel.FromTransaction).ToArray(),
        SurvivalEstimate = snapshot.SurvivalEstimate,
        SurvivalMessage = snapshot.SurvivalMessage
    };

    public static DashboardViewModel Empty(DateTime start, DateTime end, string? errorMessage = null) => new()
    {
        PeriodStart = start,
        PeriodEnd = end,
        ErrorMessage = errorMessage
    };
}

public sealed record DashboardBudgetViewModel(Budget Budget, long SpentInCents, long RemainingInCents,
    decimal UsagePercentage, long OverBudgetInCents)
{
    public decimal ProgressWidth => Math.Clamp(UsagePercentage, 0m, 100m);

    public static DashboardBudgetViewModel FromSummary(BudgetSummary summary) =>
        new(summary.Budget, summary.SpentInCents, summary.RemainingInCents,
            summary.UsagePercentage, summary.OverBudgetInCents);
}

public sealed record DashboardSavingsGoalViewModel(SavingsGoal SavingsGoal, long ContributedInCents,
    long RemainingInCents, decimal ProgressPercentage)
{
    public decimal ProgressWidth => Math.Clamp(ProgressPercentage, 0m, 100m);

    public static DashboardSavingsGoalViewModel FromProgress(SavingsGoalProgress progress) =>
        new(progress.SavingsGoal, progress.ContributedInCents, progress.RemainingInCents,
            progress.ProgressPercentage);
}

public sealed record DashboardTransactionViewModel(Transaction Transaction, string DisplayAmount)
{
    public static DashboardTransactionViewModel FromTransaction(Transaction transaction)
    {
        var amount = Money.Format(transaction.AmountInCents);
        return new(transaction, transaction.Type == TransactionType.Expense ? $"−{amount}" : $"+{amount}");
    }
}
