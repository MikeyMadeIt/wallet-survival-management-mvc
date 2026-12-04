using System.ComponentModel.DataAnnotations;

namespace WalletSurvivalManagement.Web.Models;

public sealed class SavingsContribution
{
    public int ContributionId { get; set; }

    [Range(1, int.MaxValue)]
    public int SavingsGoalId { get; set; }

    [Range(1, int.MaxValue)]
    public int WalletId { get; set; }

    [Range(1L, long.MaxValue)]
    public long AmountInCents { get; set; }

    public DateTime ContributionDate { get; set; } = DateTime.UtcNow;

    [StringLength(500)]
    public string? Description { get; set; }

    public SavingsGoal SavingsGoal { get; set; } = null!;

    public Wallet Wallet { get; set; } = null!;
}
