using System.ComponentModel.DataAnnotations;
using WalletSurvivalManagement.Web.Models;
using WalletSurvivalManagement.Web.Services;

namespace WalletSurvivalManagement.Web.ViewModels;

public sealed record SavingsGoalListItemViewModel(int SavingsGoalId, string Name, long TargetInCents,
    long ContributedInCents, long RemainingInCents, decimal ProgressPercentage, DateTime? TargetDate)
{
    public decimal ProgressWidth => Math.Clamp(ProgressPercentage, 0m, 100m);
    public bool IsComplete => RemainingInCents == 0;
    public static SavingsGoalListItemViewModel FromProgress(SavingsGoalProgress progress) => new(
        progress.SavingsGoal.SavingsGoalId, progress.SavingsGoal.Name,
        progress.SavingsGoal.TargetAmountInCents, progress.ContributedInCents,
        progress.RemainingInCents, progress.ProgressPercentage, progress.SavingsGoal.TargetDate);
}

public sealed record SavingsIndexViewModel(IReadOnlyList<SavingsGoalListItemViewModel> Goals)
{
    public string? ErrorMessage { get; init; }
}
public sealed record SavingsContributionRowViewModel(DateTime ContributionDate, string WalletName,
    long AmountInCents, string? Description);
public sealed record SavingsDetailsViewModel(SavingsGoalListItemViewModel Goal, DateTime CreatedAt,
    IReadOnlyList<SavingsContributionRowViewModel> Contributions);
public sealed record SavingsWalletOption(int WalletId, string Name, long BalanceInCents);
public sealed record SavingsContributionFormViewModel(RecordSavingsContributionInputModel Input,
    IReadOnlyList<SavingsWalletOption> Wallets, string GoalName);
public sealed record DeleteSavingsGoalViewModel(int SavingsGoalId, string Name, long ContributedInCents);

public class SavingsGoalInputModel
{
    [Required(ErrorMessage = "Enter a goal name.")]
    [StringLength(100, ErrorMessage = "Goal name must be 100 characters or fewer.")]
    public string Name { get; set; } = string.Empty;
    [Range(typeof(decimal), "0.01", "92233720368547758.07", ErrorMessage = "Target must be positive and within the supported range.")]
    public decimal TargetAmountInPesos { get; set; }
    [DataType(DataType.Date)]
    public DateTime? TargetDate { get; set; }
}

public sealed class EditSavingsGoalInputModel : SavingsGoalInputModel
{
    [Range(1, int.MaxValue)]
    public int SavingsGoalId { get; set; }
}

public sealed class RecordSavingsContributionInputModel
{
    [Range(1, int.MaxValue, ErrorMessage = "Select a wallet.")]
    public int WalletId { get; set; }
    [Range(typeof(decimal), "0.01", "92233720368547758.07", ErrorMessage = "Contribution must be positive and within the supported range.")]
    public decimal AmountInPesos { get; set; }
    [Required(ErrorMessage = "Choose a contribution date.")]
    [DataType(DataType.Date)]
    public DateTime? ContributionDate { get; set; } = DateTime.Today;
    [StringLength(500, ErrorMessage = "Notes must be 500 characters or fewer.")]
    public string? Description { get; set; }
}
