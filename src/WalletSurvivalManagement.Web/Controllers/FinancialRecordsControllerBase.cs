using Microsoft.AspNetCore.Mvc;
using WalletSurvivalManagement.Web.Models;
using WalletSurvivalManagement.Web.Repositories.Interfaces;
using WalletSurvivalManagement.Web.Services;
using WalletSurvivalManagement.Web.Services.Interfaces;
using WalletSurvivalManagement.Web.ViewModels;

namespace WalletSurvivalManagement.Web.Controllers;

public abstract class FinancialRecordsControllerBase(
    ITransactionService history,
    IWalletService wallets) : Controller
{
    private const int PageSize = 20;

    protected abstract TransactionType RecordType { get; }
    protected abstract string RecordTypeName { get; }
    protected abstract string ControllerName { get; }
    protected abstract Task<ServiceResult<Transaction>> RecordAsync(
        int walletId, long amountInCents, string category, string? description,
        DateTime transactionDate, CancellationToken cancellationToken);

    [HttpGet]
    public async Task<IActionResult> Index(
        string? category, DateTime? startDate, DateTime? endDate, int page = 1,
        CancellationToken cancellationToken = default)
    {
        ViewData["Title"] = $"{RecordTypeName} history";
        var normalizedCategory = string.IsNullOrWhiteSpace(category) ? null : category.Trim();
        if (page < 1)
        {
            ModelState.AddModelError(nameof(page), "Page must be 1 or greater.");
            page = 1;
        }

        if (!ModelState.IsValid)
        {
            return View("Index", EmptyHistory(normalizedCategory, startDate, endDate, page,
                "The selected history filters are invalid."));
        }

        var filter = new TransactionFilter
        {
            Type = RecordType,
            Category = normalizedCategory,
            StartDate = startDate?.Date,
            EndDate = endDate?.Date,
            PageNumber = page,
            PageSize = PageSize
        };

        var result = await history.GetHistoryAsync(filter, cancellationToken);
        if (!result.IsSuccess || result.Data is null)
        {
            AddErrors(result.ValidationErrors, result.Message);
            return View("Index", EmptyHistory(normalizedCategory, startDate, endDate, page,
                "History could not be loaded. Review the filters or try again shortly."));
        }

        var walletResult = await wallets.GetAllAsync(cancellationToken);
        if (!walletResult.IsSuccess || walletResult.Data is null)
        {
            ModelState.AddModelError(string.Empty, walletResult.Message);
            return View("Index", EmptyHistory(normalizedCategory, startDate, endDate, page,
                "Wallet information could not be loaded. Try again shortly."));
        }

        var walletNames = walletResult.Data.ToDictionary(wallet => wallet.WalletId, wallet => wallet.Name);
        var items = result.Data.Items.Select(transaction => new TransactionHistoryRowViewModel(
            transaction.TransactionId,
            walletNames.GetValueOrDefault(transaction.WalletId, "Wallet unavailable"),
            transaction.TransactionDate,
            transaction.Category,
            transaction.Description,
            transaction.AmountInCents,
            Money.Format(transaction.AmountInCents))).ToArray();

        return View("Index", new TransactionHistoryViewModel(items, RecordTypeName, ControllerName,
            normalizedCategory, startDate?.Date, endDate?.Date,
            result.Data.PageNumber, result.Data.PageSize, result.Data.TotalCount));
    }

    [HttpGet]
    public async Task<IActionResult> Details(int id, CancellationToken cancellationToken)
    {
        var result = await history.GetByIdAsync(id, cancellationToken);
        if (!result.IsSuccess || result.Data is null)
        {
            if (id <= 0 || result.Message.Contains("not found", StringComparison.OrdinalIgnoreCase)) return NotFound();
            TempData["ErrorMessage"] = result.Message;
            return RedirectToAction(nameof(Index));
        }
        if (result.Data.Type != RecordType) return NotFound();
        ViewData["Title"] = $"{RecordTypeName} details";
        var transaction = result.Data;
        return View("Details", new TransactionDetailsViewModel(transaction.TransactionId,
            RecordTypeName, ControllerName, transaction.Wallet.Name, transaction.TransactionDate,
            transaction.CreatedAt, transaction.Category, transaction.Description,
            transaction.AmountInCents));
    }

    [HttpGet]
    public async Task<IActionResult> Create(CancellationToken cancellationToken)
    {
        ViewData["Title"] = $"Record {RecordTypeName.ToLowerInvariant()}";
        return View("Create", await BuildFormAsync(new FinancialRecordInputModel(), cancellationToken));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create([Bind(Prefix = "Input")] FinancialRecordInputModel input, CancellationToken cancellationToken)
    {
        input.Category = input.Category?.Trim() ?? string.Empty;
        input.Description = string.IsNullOrWhiteSpace(input.Description) ? null : input.Description.Trim();
        ValidateInput(input);
        if (!ModelState.IsValid)
            return View("Create", await BuildFormAsync(input, cancellationToken));

        var walletResult = await wallets.GetByIdAsync(input.WalletId, cancellationToken);
        if (!walletResult.IsSuccess || walletResult.Data is null)
        {
            AddErrors(walletResult.ValidationErrors, walletResult.Message, "Input." + nameof(input.WalletId));
            return View("Create", await BuildFormAsync(input, cancellationToken));
        }

        var cents = Money.ToCents(input.AmountInPesos);
        var result = await RecordAsync(input.WalletId, cents, input.Category, input.Description,
            input.TransactionDate!.Value.Date, cancellationToken);
        if (!result.IsSuccess || result.Data is null)
        {
            AddErrors(result.ValidationErrors, result.Message,
                result.Message.Contains("balance", StringComparison.OrdinalIgnoreCase) ? "Input." + nameof(input.AmountInPesos) : string.Empty);
            return View("Create", await BuildFormAsync(input, cancellationToken));
        }

        TempData["SuccessMessage"] = result.Message;
        return RedirectToAction(nameof(Details), new { id = result.Data.TransactionId });
    }

    protected void ValidateInput(FinancialRecordInputModel input)
    {
        if (input.WalletId <= 0) AddFieldError("Input." + nameof(input.WalletId), "Select a wallet.");
        if (input.AmountInPesos <= 0m)
            AddFieldError("Input." + nameof(input.AmountInPesos), "Amount must be greater than zero.");
        else if (input.AmountInPesos > 92233720368547758.07m)
            AddFieldError("Input." + nameof(input.AmountInPesos), "Amount is outside the supported money range.");
        else if (decimal.Truncate(input.AmountInPesos * 100m) != input.AmountInPesos * 100m)
            AddFieldError("Input." + nameof(input.AmountInPesos), "Enter an amount with no more than two decimal places.");
        if (string.IsNullOrWhiteSpace(input.Category))
            AddFieldError("Input." + nameof(input.Category), "Enter a category or source.");
        else if (input.Category.Length > 100)
            AddFieldError("Input." + nameof(input.Category), "Category or source must be 100 characters or fewer.");
        if (input.Description?.Length > 500)
            AddFieldError("Input." + nameof(input.Description), "Description must be 500 characters or fewer.");
        if (!input.TransactionDate.HasValue)
            AddFieldError("Input." + nameof(input.TransactionDate), "Choose a transaction date.");
    }

    private async Task<FinancialRecordFormViewModel> BuildFormAsync(
        FinancialRecordInputModel input, CancellationToken cancellationToken)
    {
        var result = await wallets.GetAllAsync(cancellationToken);
        if (!result.IsSuccess || result.Data is null)
        {
            return new FinancialRecordFormViewModel(input, Array.Empty<FinancialRecordWalletOption>(), RecordTypeName, ControllerName)
            {
                ErrorMessage = "Wallets could not be loaded. Try again shortly."
            };
        }

        return new(input, result.Data.Select(wallet => new FinancialRecordWalletOption(
            wallet.WalletId, wallet.Name, wallet.BalanceInCents)).ToArray(), RecordTypeName, ControllerName);
    }

    private TransactionHistoryViewModel EmptyHistory(
        string? category, DateTime? startDate, DateTime? endDate, int page, string errorMessage) =>
        new TransactionHistoryViewModel(Array.Empty<TransactionHistoryRowViewModel>(), RecordTypeName, ControllerName,
            category, startDate?.Date, endDate?.Date, page, PageSize, 0)
        {
            ErrorMessage = errorMessage
        };

    private void AddErrors(IReadOnlyList<string> errors, string message, string field = "")
    {
        if (errors.Count == 0)
        {
            ModelState.AddModelError(field, message);
            return;
        }

        foreach (var error in errors) ModelState.AddModelError(field, error);
    }

    private void AddFieldError(string field, string message)
    {
        if (ModelState[field]?.Errors.Count is null or 0)
            ModelState.AddModelError(field, message);
    }
}
