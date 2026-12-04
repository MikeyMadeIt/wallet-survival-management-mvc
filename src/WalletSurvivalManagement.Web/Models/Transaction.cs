using System.ComponentModel.DataAnnotations;

namespace WalletSurvivalManagement.Web.Models;

public sealed class Transaction
{
    public int TransactionId { get; set; }

    [Range(1, int.MaxValue)]
    public int WalletId { get; set; }

    [EnumDataType(typeof(TransactionType))]
    public TransactionType Type { get; set; }

    [Range(1L, long.MaxValue)]
    public long AmountInCents { get; set; }

    [Required]
    [StringLength(100)]
    public string Category { get; set; } = string.Empty;

    [StringLength(500)]
    public string? Description { get; set; }

    public DateTime TransactionDate { get; set; } = DateTime.UtcNow;

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public Wallet Wallet { get; set; } = null!;
}
