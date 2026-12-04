using Microsoft.AspNetCore.Mvc;
using WalletSurvivalManagement.Web.Models;
using WalletSurvivalManagement.Web.Services.Interfaces;
using WalletSurvivalManagement.Web.ViewModels;

namespace WalletSurvivalManagement.Web.Controllers;

public sealed class SavingsController(ISavingsService savings, IWalletService wallets,
    ILogger<SavingsController> logger) : Controller
{
    [HttpGet]
    public async Task<IActionResult> Index(CancellationToken cancellationToken)
    {
        ViewData["Title"] = "Savings goals";
        var result = await savings.GetGoalsAsync(cancellationToken);
        if (!result.IsSuccess || result.Data is null)
        {
            logger.LogWarning("Savings goals could not be loaded: {Message}", result.Message);
            return View(new SavingsIndexViewModel(Array.Empty<SavingsGoalListItemViewModel>())
            {
                ErrorMessage = "Savings goals could not be loaded. Try again shortly."
            });
        }
        return View(new SavingsIndexViewModel(result.Data.Select(SavingsGoalListItemViewModel.FromProgress).ToArray()));
    }

    [HttpGet]
    public async Task<IActionResult> Details(int id, CancellationToken cancellationToken)
    {
        var goalResult = await savings.GetGoalAsync(id, cancellationToken);
        if (!goalResult.IsSuccess || goalResult.Data is null) return NotFound();
        var contributionsResult = await savings.GetContributionsAsync(id, cancellationToken);
        if (!contributionsResult.IsSuccess || contributionsResult.Data is null)
        {
            TempData["ErrorMessage"] = contributionsResult.Message;
            return RedirectToAction(nameof(Index));
        }
        var walletResult = await wallets.GetAllAsync(cancellationToken);
        var walletNames = walletResult.IsSuccess && walletResult.Data is not null
            ? walletResult.Data.ToDictionary(wallet => wallet.WalletId, wallet => wallet.Name)
            : new Dictionary<int, string>();
        var progress = goalResult.Data;
        ViewData["Title"] = progress.SavingsGoal.Name;
        return View(new SavingsDetailsViewModel(SavingsGoalListItemViewModel.FromProgress(progress),
            progress.SavingsGoal.CreatedAt, contributionsResult.Data.Select(contribution =>
                new SavingsContributionRowViewModel(contribution.ContributionDate,
                    walletNames.GetValueOrDefault(contribution.WalletId, "Wallet unavailable"),
                    contribution.AmountInCents, contribution.Description)).ToArray()));
    }

    [HttpGet]
    public IActionResult Create()
    {
        ViewData["Title"] = "Create savings goal";
        return View(new SavingsGoalInputModel());
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(SavingsGoalInputModel input, CancellationToken cancellationToken)
    {
        Normalize(input);
        ValidateAmount(input.TargetAmountInPesos, nameof(input.TargetAmountInPesos));
        if (!ModelState.IsValid) return View(input);
        var result = await savings.CreateGoalAsync(input.Name, Money.ToCents(input.TargetAmountInPesos),
            input.TargetDate?.Date, cancellationToken);
        if (!result.IsSuccess || result.Data is null)
        {
            AddErrors(result.ValidationErrors, result.Message);
            return View(input);
        }
        TempData["SuccessMessage"] = result.Message;
        return RedirectToAction(nameof(Details), new { id = result.Data.SavingsGoal.SavingsGoalId });
    }

    [HttpGet]
    public async Task<IActionResult> Edit(int id, CancellationToken cancellationToken)
    {
        var result = await savings.GetGoalAsync(id, cancellationToken);
        if (!result.IsSuccess || result.Data is null) return NotFound();
        var goal = result.Data.SavingsGoal;
        ViewData["Title"] = "Edit savings goal";
        return View(new EditSavingsGoalInputModel { SavingsGoalId = goal.SavingsGoalId, Name = goal.Name,
            TargetAmountInPesos = Money.ToPesos(goal.TargetAmountInCents), TargetDate = goal.TargetDate?.Date });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(EditSavingsGoalInputModel input, CancellationToken cancellationToken)
    {
        Normalize(input);
        ValidateAmount(input.TargetAmountInPesos, nameof(input.TargetAmountInPesos));
        if (!ModelState.IsValid) return View(input);
        var result = await savings.UpdateGoalAsync(input.SavingsGoalId, input.Name,
            Money.ToCents(input.TargetAmountInPesos), input.TargetDate?.Date, cancellationToken);
        if (!result.IsSuccess || result.Data is null)
        {
            if (result.Message.Contains("not found", StringComparison.OrdinalIgnoreCase)) return NotFound();
            AddErrors(result.ValidationErrors, result.Message);
            return View(input);
        }
        TempData["SuccessMessage"] = result.Message;
        return RedirectToAction(nameof(Details), new { id = result.Data.SavingsGoal.SavingsGoalId });
    }

    [HttpGet]
    public async Task<IActionResult> Contribution(int id, CancellationToken cancellationToken)
    {
        var goal = await savings.GetGoalAsync(id, cancellationToken);
        if (!goal.IsSuccess || goal.Data is null) return NotFound();
        if (goal.Data.RemainingInCents <= 0)
        {
            TempData["ErrorMessage"] = "This savings goal is complete and cannot receive additional contributions.";
            return RedirectToAction(nameof(Details), new { id });
        }
        ViewData["Title"] = "Add contribution";
        return View(await BuildContributionFormAsync(id, goal.Data.SavingsGoal.Name,
            new RecordSavingsContributionInputModel(), cancellationToken));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Contribution(int id, [Bind(Prefix = "Input")] RecordSavingsContributionInputModel input,
        CancellationToken cancellationToken)
    {
        input.Description = string.IsNullOrWhiteSpace(input.Description) ? null : input.Description.Trim();
        ValidateAmount(input.AmountInPesos, nameof(input.AmountInPesos), prefixInput: true);
        if (input.Description?.Length > 500)
            ModelState.AddModelError("Input." + nameof(input.Description), "Notes must be 500 characters or fewer.");
        var goal = await savings.GetGoalAsync(id, cancellationToken);
        if (!goal.IsSuccess || goal.Data is null) return NotFound();
        if (goal.Data.RemainingInCents <= 0)
        {
            ModelState.AddModelError(string.Empty, "This savings goal is complete and cannot receive additional contributions.");
            return View(await BuildContributionFormAsync(id, goal.Data.SavingsGoal.Name, input, cancellationToken));
        }
        if (!ModelState.IsValid)
            return View(await BuildContributionFormAsync(id, goal.Data.SavingsGoal.Name, input, cancellationToken));
        var wallet = await wallets.GetByIdAsync(input.WalletId, cancellationToken);
        if (!wallet.IsSuccess || wallet.Data is null)
        {
            ModelState.AddModelError("Input." + nameof(input.WalletId), "Select an existing wallet.");
            return View(await BuildContributionFormAsync(id, goal.Data.SavingsGoal.Name, input, cancellationToken));
        }
        var result = await savings.RecordContributionAsync(id, input.WalletId,
            Money.ToCents(input.AmountInPesos), input.Description, input.ContributionDate!.Value.Date, cancellationToken);
        if (!result.IsSuccess || result.Data is null)
        {
            AddErrors(result.ValidationErrors, result.Message, result.Message.Contains("balance", StringComparison.OrdinalIgnoreCase)
                || result.Message.Contains("goal", StringComparison.OrdinalIgnoreCase) ? "Input." + nameof(input.AmountInPesos) : string.Empty);
            return View(await BuildContributionFormAsync(id, goal.Data.SavingsGoal.Name, input, cancellationToken));
        }
        TempData["SuccessMessage"] = result.Message;
        return RedirectToAction(nameof(Details), new { id });
    }

    [HttpGet]
    public async Task<IActionResult> Delete(int id, CancellationToken cancellationToken)
    {
        var result = await savings.GetGoalAsync(id, cancellationToken);
        if (!result.IsSuccess || result.Data is null) return NotFound();
        ViewData["Title"] = "Delete savings goal";
        return View(new DeleteSavingsGoalViewModel(id, result.Data.SavingsGoal.Name,
            result.Data.ContributedInCents));
    }

    [HttpPost, ActionName("Delete"), ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteConfirmed(int id, CancellationToken cancellationToken)
    {
        var result = await savings.DeleteGoalAsync(id, cancellationToken);
        if (!result.IsSuccess)
        {
            if (result.Message.Contains("not found", StringComparison.OrdinalIgnoreCase)) return NotFound();
            TempData["ErrorMessage"] = result.Message;
            return RedirectToAction(nameof(Delete), new { id });
        }
        TempData["SuccessMessage"] = result.Message;
        return RedirectToAction(nameof(Index));
    }

    private async Task<SavingsContributionFormViewModel> BuildContributionFormAsync(int id, string name,
        RecordSavingsContributionInputModel input, CancellationToken cancellationToken)
    {
        var result = await wallets.GetAllAsync(cancellationToken);
        if (!result.IsSuccess || result.Data is null)
        {
            ModelState.AddModelError(string.Empty, result.Message);
            return new(input, Array.Empty<SavingsWalletOption>(), name);
        }
        return new(input, result.Data.Select(wallet => new SavingsWalletOption(wallet.WalletId,
            wallet.Name, wallet.BalanceInCents)).ToArray(), name);
    }

    private void Normalize(SavingsGoalInputModel input) => input.Name = input.Name?.Trim() ?? string.Empty;

    private void ValidateAmount(decimal amount, string field, bool prefixInput = false)
    {
        if (amount > 0m && amount <= 92233720368547758.07m && decimal.Truncate(amount * 100m) != amount * 100m)
            ModelState.AddModelError(prefixInput ? "Input." + field : field,
                "Enter an amount with no more than two decimal places.");
    }

    private void AddErrors(IReadOnlyList<string> errors, string message, string field = "")
    {
        if (errors.Count == 0) ModelState.AddModelError(field, message);
        else foreach (var error in errors) ModelState.AddModelError(
            field.StartsWith("Input.", StringComparison.Ordinal) || string.IsNullOrEmpty(field) ? field : "Input." + field, error);
    }
}
