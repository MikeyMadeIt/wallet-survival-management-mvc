using System.ComponentModel.DataAnnotations;
using WalletSurvivalManagement.Web.Models;
using WalletSurvivalManagement.Web.Services;

namespace WalletSurvivalManagement.Web.ViewModels;

public sealed record BudgetListItemViewModel(int BudgetId, string Name, string Category,
    long LimitInCents, long SpentInCents, long RemainingInCents, decimal UsagePercentage,
    long OverBudgetInCents, DateTime StartDate, DateTime EndDate)
{
    public decimal ProgressWidth => Math.Clamp(UsagePercentage, 0m, 100m);
    public bool IsOverBudget => OverBudgetInCents > 0;
    public static BudgetListItemViewModel FromSummary(BudgetSummary summary) => new(
        summary.Budget.BudgetId, summary.Budget.Name, summary.Budget.Category,
        summary.Budget.AmountLimitInCents, summary.SpentInCents, summary.RemainingInCents,
        summary.UsagePercentage, summary.OverBudgetInCents, summary.Budget.StartDate,
        summary.Budget.EndDate);
}

public sealed record BudgetIndexViewModel(IReadOnlyList<BudgetListItemViewModel> Budgets)
{
    public string? ErrorMessage { get; init; }
}
public sealed record BudgetDetailsViewModel(BudgetListItemViewModel Budget, DateTime CreatedAt);
public sealed record DeleteBudgetViewModel(int BudgetId, string Name, string Category);

public class BudgetInputModel
{
    [Required(ErrorMessage = "Enter a budget name.")]
    [StringLength(100, ErrorMessage = "Budget name must be 100 characters or fewer.")]
    public string Name { get; set; } = string.Empty;
    [Required(ErrorMessage = "Enter a category.")]
    [StringLength(100, ErrorMessage = "Category must be 100 characters or fewer.")]
    public string Category { get; set; } = string.Empty;
    [Range(typeof(decimal), "0.01", "92233720368547758.07", ErrorMessage = "Amount must be positive and within the supported range.")]
    public decimal AmountInPesos { get; set; }
    [Required(ErrorMessage = "Choose a start date.")]
    [DataType(DataType.Date)]
    public DateTime? StartDate { get; set; }
    [Required(ErrorMessage = "Choose an end date.")]
    [DataType(DataType.Date)]
    public DateTime? EndDate { get; set; }
}

public sealed class EditBudgetInputModel : BudgetInputModel
{
    [Range(1, int.MaxValue)]
    public int BudgetId { get; set; }
}
