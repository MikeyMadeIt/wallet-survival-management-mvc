using Microsoft.AspNetCore.Mvc;
using WalletSurvivalManagement.Web.Models;
using WalletSurvivalManagement.Web.Services.Interfaces;
using WalletSurvivalManagement.Web.ViewModels;

namespace WalletSurvivalManagement.Web.Controllers;

public sealed class BudgetController(IBudgetService budgets, ILogger<BudgetController> logger) : Controller
{
    [HttpGet]
    public async Task<IActionResult> Index(CancellationToken cancellationToken)
    {
        ViewData["Title"] = "Budgets";
        var result = await budgets.GetAllAsync(cancellationToken);
        if (!result.IsSuccess || result.Data is null)
        {
            logger.LogWarning("Budget list could not be loaded: {Message}", result.Message);
            return View(new BudgetIndexViewModel(Array.Empty<BudgetListItemViewModel>())
            {
                ErrorMessage = "Budgets could not be loaded. Try again shortly."
            });
        }
        return View(new BudgetIndexViewModel(result.Data.Select(BudgetListItemViewModel.FromSummary).ToArray()));
    }

    [HttpGet]
    public async Task<IActionResult> Details(int id, CancellationToken cancellationToken)
    {
        var result = await budgets.GetByIdAsync(id, cancellationToken);
        if (!result.IsSuccess || result.Data is null) return NotFound();
        ViewData["Title"] = result.Data.Budget.Name;
        return View(new BudgetDetailsViewModel(BudgetListItemViewModel.FromSummary(result.Data), result.Data.Budget.CreatedAt));
    }

    [HttpGet]
    public IActionResult Create()
    {
        ViewData["Title"] = "Create budget";
        return View(new BudgetInputModel { StartDate = DateTime.Today, EndDate = DateTime.Today });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(BudgetInputModel input, CancellationToken cancellationToken)
    {
        Normalize(input);
        ValidateInput(input);
        if (!ModelState.IsValid) return View(input);
        var result = await budgets.CreateAsync(input.Name, input.Category, Money.ToCents(input.AmountInPesos),
            input.StartDate!.Value.Date, input.EndDate!.Value.Date, cancellationToken);
        if (!result.IsSuccess || result.Data is null)
        {
            AddErrors(result.ValidationErrors, result.Message);
            return View(input);
        }
        TempData["SuccessMessage"] = result.Message;
        return RedirectToAction(nameof(Details), new { id = result.Data.BudgetId });
    }

    [HttpGet]
    public async Task<IActionResult> Edit(int id, CancellationToken cancellationToken)
    {
        var result = await budgets.GetByIdAsync(id, cancellationToken);
        if (!result.IsSuccess || result.Data is null) return NotFound();
        var budget = result.Data.Budget;
        ViewData["Title"] = "Edit budget";
        return View(new EditBudgetInputModel { BudgetId = budget.BudgetId, Name = budget.Name,
            Category = budget.Category, AmountInPesos = Money.ToPesos(budget.AmountLimitInCents),
            StartDate = budget.StartDate.Date, EndDate = budget.EndDate.Date });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(EditBudgetInputModel input, CancellationToken cancellationToken)
    {
        Normalize(input);
        ValidateInput(input);
        if (!ModelState.IsValid) return View(input);
        var result = await budgets.UpdateAsync(input.BudgetId, input.Name, input.Category,
            Money.ToCents(input.AmountInPesos), input.StartDate!.Value.Date, input.EndDate!.Value.Date, cancellationToken);
        if (!result.IsSuccess || result.Data is null)
        {
            if (result.Message.Contains("not found", StringComparison.OrdinalIgnoreCase)) return NotFound();
            AddErrors(result.ValidationErrors, result.Message);
            return View(input);
        }
        TempData["SuccessMessage"] = result.Message;
        return RedirectToAction(nameof(Details), new { id = result.Data.BudgetId });
    }

    [HttpGet]
    public async Task<IActionResult> Delete(int id, CancellationToken cancellationToken)
    {
        var result = await budgets.GetByIdAsync(id, cancellationToken);
        if (!result.IsSuccess || result.Data is null) return NotFound();
        ViewData["Title"] = "Delete budget";
        return View(new DeleteBudgetViewModel(result.Data.Budget.BudgetId, result.Data.Budget.Name,
            result.Data.Budget.Category));
    }

    [HttpPost, ActionName("Delete"), ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteConfirmed(int id, CancellationToken cancellationToken)
    {
        var result = await budgets.DeleteAsync(id, cancellationToken);
        if (!result.IsSuccess)
        {
            if (result.Message.Contains("not found", StringComparison.OrdinalIgnoreCase)) return NotFound();
            TempData["ErrorMessage"] = result.Message;
            return RedirectToAction(nameof(Delete), new { id });
        }
        TempData["SuccessMessage"] = result.Message;
        return RedirectToAction(nameof(Index));
    }

    private void Normalize(BudgetInputModel input)
    {
        input.Name = input.Name?.Trim() ?? string.Empty;
        input.Category = input.Category?.Trim() ?? string.Empty;
    }

    private void ValidateInput(BudgetInputModel input)
    {
        if (input.AmountInPesos > 0 && input.AmountInPesos <= 92233720368547758.07m &&
            decimal.Truncate(input.AmountInPesos * 100m) != input.AmountInPesos * 100m)
            ModelState.AddModelError(nameof(input.AmountInPesos), "Enter an amount with no more than two decimal places.");
        if (input.StartDate.HasValue && input.EndDate.HasValue && input.EndDate.Value.Date < input.StartDate.Value.Date)
            ModelState.AddModelError(nameof(input.EndDate), "End date must be on or after the start date.");
    }

    private void AddErrors(IReadOnlyList<string> errors, string message)
    {
        if (errors.Count == 0) ModelState.AddModelError(string.Empty, message);
        else foreach (var error in errors) ModelState.AddModelError(string.Empty, error);
    }
}
