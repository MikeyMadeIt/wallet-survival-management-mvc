using Microsoft.AspNetCore.Mvc;
using WalletSurvivalManagement.Web.Algorithms;
using WalletSurvivalManagement.Web.Models;
using WalletSurvivalManagement.Web.Repositories.Interfaces;
using WalletSurvivalManagement.Web.Services.Interfaces;
using WalletSurvivalManagement.Web.ViewModels;

namespace WalletSurvivalManagement.Web.Controllers;

public sealed class TransactionsController(
    ITransactionService transactions,
    IWalletService wallets) : Controller
{
    private const int PageSize = 20;

    [HttpGet]
    public async Task<IActionResult> Index(
        TransactionType? type, int? walletId, string? category, string? keyword,
        DateTime? startDate, DateTime? endDate,
        TransactionSortOrder sort = TransactionSortOrder.DateDescending, int page = 1,
        CancellationToken cancellationToken = default)
    {
        ViewData["Title"] = "Transaction history";
        var filterVm = new TransactionHistoryFilterViewModel
        {
            Type = type, WalletId = walletId,
            Category = string.IsNullOrWhiteSpace(category) ? null : category.Trim(),
            Keyword = string.IsNullOrWhiteSpace(keyword) ? null : keyword.Trim(),
            StartDate = startDate?.Date, EndDate = endDate?.Date,
            Sort = sort, Page = page
        };

        if (page < 1 || page > 1_000_000) ModelState.AddModelError(nameof(page), "Page must be 1 or greater.");
        if (type.HasValue && !Enum.IsDefined(type.Value)) ModelState.AddModelError(nameof(type), "Select a valid transaction type.");
        if (!Enum.IsDefined(sort)) ModelState.AddModelError(nameof(sort), "Select a valid sorting option.");
        if (walletId is <= 0) ModelState.AddModelError(nameof(walletId), "Select a valid wallet.");
        if (filterVm.Category?.Length > 100) ModelState.AddModelError(nameof(category), "Category must be 100 characters or fewer.");
        if (filterVm.Keyword?.Length > 100) ModelState.AddModelError(nameof(keyword), "Search text must be 100 characters or fewer.");
        if (startDate.HasValue && endDate.HasValue && startDate.Value.Date > endDate.Value.Date)
            ModelState.AddModelError(nameof(endDate), "End date must be on or after the start date.");

        var walletResult = await wallets.GetAllAsync(cancellationToken);
        if (!walletResult.IsSuccess || walletResult.Data is null)
            return View(new TransactionHistoryPageViewModel(filterVm, [], [], 1, PageSize, 0)
            {
                ErrorMessage = "Transaction history could not be loaded. Try again shortly."
            });
        if (walletId.HasValue && walletResult.Data.All(wallet => wallet.WalletId != walletId.Value))
            ModelState.AddModelError(nameof(walletId), "The selected wallet was not found.");
        if (!ModelState.IsValid)
            return View(new TransactionHistoryPageViewModel(filterVm, [], walletResult.Data, Math.Max(page, 1), PageSize, 0)
            {
                ErrorMessage = "The selected filters are invalid. Review them and try again."
            });

        var filter = new TransactionFilter
        {
            Type = type, WalletId = walletId, Category = filterVm.Category, Keyword = filterVm.Keyword,
            StartDate = startDate?.Date, EndDate = endDate?.Date, PageNumber = page, PageSize = PageSize
        };
        var result = await transactions.GetHistoryAsync(filter, cancellationToken);
        if (!result.IsSuccess || result.Data is null)
        {
            ModelState.AddModelError(string.Empty, result.Message);
            return View(new TransactionHistoryPageViewModel(filterVm, [], walletResult.Data, page, PageSize, 0)
            {
                ErrorMessage = "Transaction history could not be loaded. Try again shortly."
            });
        }

        IReadOnlyList<Transaction> pageItems = result.Data.Items;
        if (sort != TransactionSortOrder.DateDescending)
        {
            var sorted = await transactions.SortHistoryAsync(filter, sort, cancellationToken);
            if (sorted.IsSuccess && sorted.Data is not null) pageItems = sorted.Data;
            else ModelState.AddModelError(string.Empty, sorted.Message);
        }
        var walletNames = walletResult.Data.ToDictionary(wallet => wallet.WalletId, wallet => wallet.Name);
        var items = pageItems.Select(item => new TransactionHistoryItemViewModel(item.TransactionId,
            item.TransactionDate, item.Type, item.Category, item.Description,
            walletNames.GetValueOrDefault(item.WalletId, "Wallet unavailable"), item.AmountInCents)).ToArray();
        return View(new TransactionHistoryPageViewModel(filterVm, items, walletResult.Data,
            result.Data.PageNumber, result.Data.PageSize, result.Data.TotalCount));
    }

    [HttpGet]
    public async Task<IActionResult> Details(int id, CancellationToken cancellationToken = default)
    {
        if (id <= 0) return NotFound();
        var result = await transactions.GetByIdAsync(id, cancellationToken);
        if (!result.IsSuccess || result.Data is null)
            return result.Message.Contains("not found", StringComparison.OrdinalIgnoreCase) ? NotFound() : StatusCode(500);
        ViewData["Title"] = "Transaction details";
        return View(new TransactionDetailsPageViewModel(result.Data));
    }
}
