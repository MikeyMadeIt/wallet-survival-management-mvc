using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using WalletSurvivalManagement.Web.Models;

namespace WalletSurvivalManagement.Web.ViewModels;

public sealed class FinancialRecordInputModel
{
    [Range(1, int.MaxValue, ErrorMessage = "Select a valid wallet.")]
    public int WalletId { get; set; }

    [Range(typeof(decimal), "0.01", "92233720368547758.07", ErrorMessage = "Enter an amount greater than zero with no more than two decimal places.")]
    [DataType(DataType.Currency)]
    public decimal AmountInPesos { get; set; }

    [Required(ErrorMessage = "Enter a category or source.")]
    [StringLength(100, ErrorMessage = "Category or source must be 100 characters or fewer.")]
    public string Category { get; set; } = string.Empty;

    [StringLength(500, ErrorMessage = "Description must be 500 characters or fewer.")]
    public string? Description { get; set; }

    [Required(ErrorMessage = "Choose a transaction date.")]
    [DataType(DataType.Date)]
    public DateTime? TransactionDate { get; set; } = DateTime.Today;
}

public sealed record FinancialRecordWalletOption(int WalletId, string Name, long BalanceInCents);

public sealed record FinancialRecordFormViewModel(
    FinancialRecordInputModel Input,
    IReadOnlyList<FinancialRecordWalletOption> Wallets,
    string RecordTypeName,
    string ControllerName)
{
    public string? ErrorMessage { get; init; }
}

public sealed record TransactionHistoryRowViewModel(
    int TransactionId,
    string WalletName,
    DateTime TransactionDate,
    string Category,
    string? Description,
    long AmountInCents,
    string DisplayAmount);

public sealed record TransactionHistoryViewModel(
    IReadOnlyList<TransactionHistoryRowViewModel> Items,
    string RecordTypeName,
    string ControllerName,
    string? Category,
    DateTime? StartDate,
    DateTime? EndDate,
    int PageNumber,
    int PageSize,
    int TotalCount)
{
    public int PageCount => TotalCount == 0 ? 0 : (TotalCount + PageSize - 1) / PageSize;
    public bool HasPreviousPage => PageNumber > 1;
    public bool HasNextPage => PageNumber < PageCount;
    public string? ErrorMessage { get; init; }
}

public sealed record TransactionDetailsViewModel(
    int TransactionId,
    string RecordTypeName,
    string ControllerName,
    string WalletName,
    DateTime TransactionDate,
    DateTime CreatedAt,
    string Category,
    string? Description,
    long AmountInCents);
