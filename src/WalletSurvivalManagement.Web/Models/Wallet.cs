using System.ComponentModel.DataAnnotations;

namespace WalletSurvivalManagement.Web.Models;

public sealed class Wallet
{
    public int WalletId { get; set; }

    [Required]
    [StringLength(100)]
    public string Name { get; set; } = string.Empty;

    [Range(0L, long.MaxValue)]
    public long BalanceInCents { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;

    public ICollection<Transaction> Transactions { get; set; } = new List<Transaction>();

    public ICollection<SavingsContribution> SavingsContributions { get; set; } =
        new List<SavingsContribution>();
}
