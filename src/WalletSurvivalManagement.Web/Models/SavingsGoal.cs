using System.ComponentModel.DataAnnotations;

namespace WalletSurvivalManagement.Web.Models;

public sealed class SavingsGoal
{
    public int SavingsGoalId { get; set; }

    [Required]
    [StringLength(100)]
    public string Name { get; set; } = string.Empty;

    [Range(1L, long.MaxValue)]
    public long TargetAmountInCents { get; set; }

    public DateTime? TargetDate { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public ICollection<SavingsContribution> Contributions { get; set; } =
        new List<SavingsContribution>();
}
