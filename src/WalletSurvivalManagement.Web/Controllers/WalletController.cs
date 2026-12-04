using Microsoft.AspNetCore.Mvc;
using WalletSurvivalManagement.Web.Services.Interfaces;
using WalletSurvivalManagement.Web.ViewModels;

namespace WalletSurvivalManagement.Web.Controllers;

public sealed class WalletController(IWalletService wallets, ILogger<WalletController> logger) : Controller
{
    [HttpGet]
    public async Task<IActionResult> Index(CancellationToken cancellationToken)
    {
        ViewData["Title"] = "Wallets";
        ViewData["PageTitle"] = "Your wallets";
        var result = await wallets.GetAllAsync(cancellationToken);
        if (!result.IsSuccess || result.Data is null)
        {
            logger.LogWarning("Wallet list could not be loaded: {Message}", result.Message);
            return View(new WalletIndexViewModel(Array.Empty<WalletListItemViewModel>())
            {
                ErrorMessage = "Wallets could not be loaded. Try again shortly."
            });
        }

        return View(new WalletIndexViewModel(result.Data.Select(WalletViewModelMapping.ToListItem).ToArray()));
    }

    [HttpGet]
    public async Task<IActionResult> Details(int id, CancellationToken cancellationToken)
    {
        var result = await wallets.GetByIdAsync(id, cancellationToken);
        if (!result.IsSuccess || result.Data is null) return NotFound();
        ViewData["Title"] = result.Data.Name;
        ViewData["PageTitle"] = result.Data.Name;
        return View(WalletViewModelMapping.ToDetails(result.Data));
    }

    [HttpGet]
    public IActionResult Create()
    {
        ViewData["Title"] = "Create wallet";
        return View(new CreateWalletInputModel());
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(CreateWalletInputModel input, CancellationToken cancellationToken)
    {
        input.Name = input.Name?.Trim() ?? string.Empty;
        if (!ModelState.IsValid) return View(input);

        var result = await wallets.CreateAsync(input.Name, cancellationToken);
        if (!result.IsSuccess || result.Data is null)
        {
            AddServiceErrors(result.ValidationErrors, nameof(input.Name));
            if (result.ValidationErrors.Count == 0) ModelState.AddModelError(nameof(input.Name), result.Message);
            return View(input);
        }

        TempData["SuccessMessage"] = result.Message;
        return RedirectToAction(nameof(Details), new { id = result.Data.WalletId });
    }

    [HttpGet]
    public async Task<IActionResult> Edit(int id, CancellationToken cancellationToken)
    {
        var result = await wallets.GetByIdAsync(id, cancellationToken);
        if (!result.IsSuccess || result.Data is null) return NotFound();
        ViewData["Title"] = "Edit wallet";
        return View(new EditWalletInputModel { WalletId = result.Data.WalletId, Name = result.Data.Name });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(EditWalletInputModel input, CancellationToken cancellationToken)
    {
        input.Name = input.Name?.Trim() ?? string.Empty;
        if (!ModelState.IsValid) return View(input);

        var result = await wallets.UpdateNameAsync(input.WalletId, input.Name, cancellationToken);
        if (!result.IsSuccess || result.Data is null)
        {
            if (result.Message.Contains("not found", StringComparison.OrdinalIgnoreCase)) return NotFound();
            AddServiceErrors(result.ValidationErrors, nameof(input.Name));
            if (result.ValidationErrors.Count == 0) ModelState.AddModelError(nameof(input.Name), result.Message);
            return View(input);
        }

        TempData["SuccessMessage"] = result.Message;
        return RedirectToAction(nameof(Details), new { id = result.Data.WalletId });
    }

    [HttpGet]
    public async Task<IActionResult> Delete(int id, CancellationToken cancellationToken)
    {
        var result = await wallets.GetByIdAsync(id, cancellationToken);
        if (!result.IsSuccess || result.Data is null) return NotFound();
        ViewData["Title"] = "Delete wallet";
        return View(new DeleteWalletViewModel(result.Data.WalletId, result.Data.Name,
            result.Data.BalanceInCents));
    }

    [HttpPost, ActionName("Delete")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteConfirmed(int id, CancellationToken cancellationToken)
    {
        var result = await wallets.DeleteAsync(id, cancellationToken);
        if (!result.IsSuccess)
        {
            if (result.Message.Contains("not found", StringComparison.OrdinalIgnoreCase)) return NotFound();
            TempData["ErrorMessage"] = result.Message;
            return RedirectToAction(nameof(Delete), new { id });
        }

        TempData["SuccessMessage"] = result.Message;
        return RedirectToAction(nameof(Index));
    }

    private void AddServiceErrors(IReadOnlyList<string> errors, string field)
    {
        foreach (var error in errors) ModelState.AddModelError(field, error);
    }
}
