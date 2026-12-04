using Microsoft.AspNetCore.Mvc;
using WalletSurvivalManagement.Web.Models;
using WalletSurvivalManagement.Web.Services.Interfaces;
using WalletSurvivalManagement.Web.ViewModels;

namespace WalletSurvivalManagement.Web.Controllers;

public sealed class FinancialReportsController(
    IIncomeService income,
    IExpenseService expenses,
    IWalletService wallets,
    IBudgetService budgets,
    ISavingsService savings,
    IFinancialReportService financialReports,
    ILogger<FinancialReportsController> logger) : Controller
{
    [HttpGet]
    public async Task<IActionResult> Index(DateTime? startDate, DateTime? endDate,
        CancellationToken cancellationToken = default)
    {
        var today = DateTime.Today;
        var start = (startDate ?? new DateTime(today.Year, today.Month, 1)).Date;
        var end = (endDate ?? today).Date;
        ViewData["Title"] = "Financial reports";
        ViewData["PageTitle"] = "Financial reports";
        ViewData["PageSubtitle"] = "Review cash flow and spending for a selected period.";

        if (!ModelState.IsValid || end < start)
        {
            ModelState.AddModelError(nameof(endDate), "End date must be on or after the start date.");
            return View(FinancialReportViewModel.Empty(start, end, "Choose a valid reporting period."));
        }

        // All services in this request share the scoped EF Core context. Await sequentially
        // because EF Core does not allow overlapping database operations on one context.
        var incomeResult = await income.GetTotalAsync(start, end, cancellationToken);
        var expenseResult = await expenses.GetTotalAsync(start, end, cancellationToken);
        var categoriesResult = await expenses.GetCategoryTotalsAsync(start, end, cancellationToken);
        var walletTotalsResult = await expenses.GetWalletTotalsAsync(start, end, cancellationToken);
        var walletResult = await wallets.GetAllAsync(cancellationToken);
        var budgetsResult = await budgets.GetAllAsync(cancellationToken);
        var savingsResult = await savings.GetGoalsAsync(cancellationToken);
        var survivalResult = await financialReports.EstimateOverallSurvivalAsync(start, end, cancellationToken);

        if (!incomeResult.IsSuccess || !expenseResult.IsSuccess ||
            !categoriesResult.IsSuccess || !walletTotalsResult.IsSuccess ||
            !walletResult.IsSuccess || !budgetsResult.IsSuccess ||
            !savingsResult.IsSuccess || !survivalResult.IsSuccess)
        {
            var error = new[] { incomeResult.Message, expenseResult.Message, categoriesResult.Message,
                walletTotalsResult.Message, walletResult.Message, budgetsResult.Message,
                savingsResult.Message, survivalResult.Message }
                .FirstOrDefault(message => !string.IsNullOrWhiteSpace(message));
            logger.LogWarning("Financial report could not be fully composed: {Message}", error);
            ModelState.AddModelError(string.Empty, error ?? "The report could not be generated.");
            return View(FinancialReportViewModel.Empty(start, end, error));
        }

        var walletNames = walletResult.Data!.ToDictionary(wallet => wallet.WalletId, wallet => wallet.Name);
        var categoryRows = categoriesResult.Data!.OrderByDescending(pair => pair.Value)
            .ThenBy(pair => pair.Key, StringComparer.OrdinalIgnoreCase)
            .Select(pair => new CategoryExpenseViewModel(pair.Key, pair.Value)).ToArray();
        var walletRows = walletTotalsResult.Data!.OrderByDescending(pair => pair.Value)
            .Select(pair => new WalletExpenseViewModel(walletNames.GetValueOrDefault(pair.Key, "Wallet unavailable"), pair.Value)).ToArray();
        var budgetRows = budgetsResult.Data!
            .Where(summary => summary.Budget.StartDate.Date <= end && summary.Budget.EndDate.Date >= start)
            .OrderBy(summary => summary.Budget.StartDate)
            .Select(summary => new BudgetReportViewModel(summary.Budget.Name, summary.Budget.Category,
                summary.Budget.AmountLimitInCents, summary.SpentInCents, summary.RemainingInCents,
                summary.UsagePercentage, summary.Budget.StartDate, summary.Budget.EndDate)).ToArray();
        var savingsRows = savingsResult.Data!
            .Select(goal => new SavingsReportViewModel(goal.SavingsGoal.Name, goal.SavingsGoal.TargetAmountInCents,
                goal.ContributedInCents, goal.RemainingInCents, goal.ProgressPercentage)).ToArray();
        long net;
        try { net = checked(incomeResult.Data! - expenseResult.Data!); }
        catch (OverflowException)
        {
            return View(FinancialReportViewModel.Empty(start, end, "The net cash flow exceeds the supported calculation range."));
        }
        return View(new FinancialReportViewModel(start, end, incomeResult.Data!,
            expenseResult.Data!, net, categoryRows, walletRows, budgetRows,
            savingsRows, survivalResult.Data, null));
    }
}
