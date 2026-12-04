using System.ComponentModel.DataAnnotations;
using WalletSurvivalManagement.Web.Models;

namespace WalletSurvivalManagement.Web.ViewModels;

public sealed record WalletListItemViewModel(int WalletId, string Name, long BalanceInCents, DateTime CreatedAt);

public sealed record WalletIndexViewModel(IReadOnlyList<WalletListItemViewModel> Wallets)
{
    public string? ErrorMessage { get; init; }
}

public sealed record WalletDetailsViewModel(int WalletId, string Name, long BalanceInCents, DateTime CreatedAt);

public sealed class CreateWalletInputModel
{
    [Required(ErrorMessage = "Enter a wallet name.")]
    [StringLength(100, ErrorMessage = "Wallet name must be 100 characters or fewer.")]
    public string Name { get; set; } = string.Empty;
}

public sealed class EditWalletInputModel
{
    [Range(1, int.MaxValue)]
    public int WalletId { get; set; }

    [Required(ErrorMessage = "Enter a wallet name.")]
    [StringLength(100, ErrorMessage = "Wallet name must be 100 characters or fewer.")]
    public string Name { get; set; } = string.Empty;
}

public sealed record DeleteWalletViewModel(int WalletId, string Name, long BalanceInCents);

public static class WalletViewModelMapping
{
    public static WalletListItemViewModel ToListItem(Wallet wallet) => new(wallet.WalletId, wallet.Name, wallet.BalanceInCents, wallet.CreatedAt);
    public static WalletDetailsViewModel ToDetails(Wallet wallet) => new(wallet.WalletId, wallet.Name, wallet.BalanceInCents, wallet.CreatedAt);
}
