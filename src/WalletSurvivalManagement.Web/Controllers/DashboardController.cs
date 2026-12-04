using Microsoft.AspNetCore.Mvc;
using WalletSurvivalManagement.Web.Services.Interfaces;
using WalletSurvivalManagement.Web.ViewModels;

namespace WalletSurvivalManagement.Web.Controllers;

public sealed class DashboardController(IDashboardService dashboard, ILogger<DashboardController> logger) : Controller
{
    [HttpGet]
    public async Task<IActionResult> Index(DateTime? startDate, DateTime? endDate, CancellationToken cancellationToken)
    {
        var today = DateTime.Today;
        var start = (startDate ?? new DateTime(today.Year, today.Month, 1)).Date;
        var end = (endDate ?? today).Date;
        ViewData["Title"] = "Dashboard";
        ViewData["PageTitle"] = "Your money, at a glance";
        ViewData["PageSubtitle"] = "A clear view of your wallets, spending, budgets, and savings.";

        if (!ModelState.IsValid)
        {
            logger.LogInformation("Dashboard period query parameters were invalid.");
            return View(DashboardViewModel.Empty(start, end, "Enter valid start and end dates."));
        }
        if (end < start)
        {
            return View(DashboardViewModel.Empty(start, end, "The period end date must be on or after the start date."));
        }

        var result = await dashboard.GetDashboardAsync(start, end, cancellationToken);
        if (!result.IsSuccess || result.Data is null)
        {
            logger.LogWarning("Dashboard data could not be loaded: {Message}", result.Message);
            return View(DashboardViewModel.Empty(start, end, result.Message));
        }

        return View(DashboardViewModel.FromSnapshot(result.Data));
    }
}
