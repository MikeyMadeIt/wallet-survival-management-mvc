using System.ComponentModel.DataAnnotations;
using WalletSurvivalManagement.Web.Algorithms;
using WalletSurvivalManagement.Web.Models;
using WalletSurvivalManagement.Web.Repositories.Interfaces;
using WalletSurvivalManagement.Web.Services;

namespace WalletSurvivalManagement.Web.ViewModels;

public sealed class TransactionHistoryFilterViewModel
{
    public TransactionType? Type { get; init; }
    public int? WalletId { get; init; }
    public string? Category { get; init; }
    public string? Keyword { get; init; }
    [DataType(DataType.Date)] public DateTime? StartDate { get; init; }
    [DataType(DataType.Date)] public DateTime? EndDate { get; init; }
    public TransactionSortOrder Sort { get; init; } = TransactionSortOrder.DateDescending;
    public int Page { get; init; } = 1;
}

public sealed record TransactionHistoryItemViewModel(
    int Id, DateTime Date, TransactionType Type, string Category, string? Description,
    string Wallet, long AmountInCents);

public sealed record TransactionHistoryPageViewModel(
    TransactionHistoryFilterViewModel Filter,
    IReadOnlyList<TransactionHistoryItemViewModel> Items,
    IReadOnlyList<Wallet> Wallets,
    int PageNumber, int PageSize, int TotalCount)
{
    public string? ErrorMessage { get; init; }
    public int PageCount => TotalCount == 0 ? 0 : (TotalCount + PageSize - 1) / PageSize;
}

public sealed record TransactionDetailsPageViewModel(Transaction Transaction);

public sealed record CategoryExpenseViewModel(string Category, long AmountInCents);
public sealed record WalletExpenseViewModel(string WalletName, long AmountInCents);
public sealed record BudgetReportViewModel(string Name, string Category, long LimitInCents,
    long SpentInCents, long RemainingInCents, decimal UsagePercentage, DateTime StartDate, DateTime EndDate);
public sealed record SavingsReportViewModel(string Name, long TargetInCents, long ContributedInCents,
    long RemainingInCents, decimal ProgressPercentage);

public sealed record FinancialReportViewModel(
    DateTime StartDate, DateTime EndDate,
    long TotalIncomeInCents, long TotalExpensesInCents, long NetCashFlowInCents,
    IReadOnlyList<CategoryExpenseViewModel> CategoryExpenses,
    IReadOnlyList<WalletExpenseViewModel> WalletExpenses,
    IReadOnlyList<BudgetReportViewModel> Budgets,
    IReadOnlyList<SavingsReportViewModel> SavingsGoals,
    SurvivalEstimate? SurvivalEstimate,
    string? ErrorMessage)
{
    public bool HasData => ErrorMessage is null;

    public static FinancialReportViewModel Empty(DateTime start, DateTime end, string? error = null) =>
        new(start, end, 0, 0, 0, [], [], [], [], null, error);
}
