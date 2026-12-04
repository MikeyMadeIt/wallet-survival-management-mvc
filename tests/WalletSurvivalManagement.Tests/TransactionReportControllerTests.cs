using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using WalletSurvivalManagement.Web.Algorithms;
using WalletSurvivalManagement.Web.Controllers;
using WalletSurvivalManagement.Web.Data;
using WalletSurvivalManagement.Web.DataStructures;
using WalletSurvivalManagement.Web.Models;
using WalletSurvivalManagement.Web.Repositories.Implementations;
using WalletSurvivalManagement.Web.Repositories.Interfaces;
using WalletSurvivalManagement.Web.Services.Implementations;
using WalletSurvivalManagement.Web.ViewModels;
using Xunit;

namespace WalletSurvivalManagement.Tests;

public sealed class TransactionReportControllerTests : IAsyncLifetime
{
    private SqliteConnection _connection = null!;
    private ApplicationDbContext _db = null!;
    private WalletRepository _walletRepo = null!;
    private TransactionRepository _transactionRepo = null!;
    private WalletService _walletService = null!;
    private IncomeService _income = null!;
    private ExpenseService _expense = null!;
    private BudgetService _budget = null!;
    private SavingsService _savings = null!;
    private TransactionsController _history = null!;
    private FinancialReportsController _reports = null!;

    public async Task InitializeAsync()
    {
        _connection = new SqliteConnection("Data Source=:memory:");
        await _connection.OpenAsync();
        _db = new ApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>().UseSqlite(_connection).Options);
        await _db.Database.EnsureCreatedAsync();
        _walletRepo = new WalletRepository(_db);
        _transactionRepo = new TransactionRepository(_db);
        _walletService = new WalletService(_walletRepo, NullLogger<WalletService>.Instance);
        _income = new IncomeService(_db, _walletRepo, _transactionRepo, NullLogger<IncomeService>.Instance);
        _expense = new ExpenseService(_db, _walletRepo, _transactionRepo, new ExpenseGroupingAlgorithm(), NullLogger<ExpenseService>.Instance);
        _budget = new BudgetService(new BudgetRepository(_db), _transactionRepo, new BudgetCalculationAlgorithm(), NullLogger<BudgetService>.Instance);
        _savings = new SavingsService(_db, _walletRepo, new SavingsGoalRepository(_db), new SavingsContributionRepository(_db), NullLogger<SavingsService>.Instance);
        var reportService = new FinancialReportService(_walletRepo, _transactionRepo, new SurvivalCalculationAlgorithm(), NullLogger<FinancialReportService>.Instance);
        _history = new TransactionsController(NewHistoryService(), _walletService);
        _reports = new FinancialReportsController(_income, _expense, _walletService, _budget, _savings, reportService, NullLogger<FinancialReportsController>.Instance);
        Configure(_history);
        Configure(_reports);
    }

    public async Task DisposeAsync()
    {
        await _db.DisposeAsync();
        await _connection.DisposeAsync();
    }

    [Fact]
    public async Task History_Filtering_Search_Pagination_And_Sorting_Use_Isolated_Database()
    {
        var empty = Assert.IsType<ViewResult>(await _history.Index(null, null, null, null, null, null,
            TransactionSortOrder.DateDescending, 1));
        Assert.Empty(Assert.IsType<TransactionHistoryPageViewModel>(empty.Model).Items);
        _history.ModelState.Clear();
        var wallet = (await _walletService.CreateAsync("Primary")).Data!;
        var other = (await _walletService.CreateAsync("Travel")).Data!;
        var start = new DateTime(2026, 8, 1);
        Assert.True((await _income.RecordAsync(wallet.WalletId, 15_000, "Salary", "Monthly pay", start)).IsSuccess);
        Assert.True((await _income.RecordAsync(other.WalletId, 2_000, "Reserve funding", transactionDate: start)).IsSuccess);
        Assert.True((await _expense.RecordAsync(wallet.WalletId, 1_000, "Food", "Market", start.AddDays(1))).IsSuccess);
        Assert.True((await _expense.RecordAsync(other.WalletId, 2_000, "Travel", "Bus ticket", start.AddDays(2))).IsSuccess);
        for (var i = 0; i < 20; i++)
            Assert.True((await _expense.RecordAsync(wallet.WalletId, 100 + i, "Food", $"Snack {i}", start.AddDays(3 + i))).IsSuccess);

        var filtered = Assert.IsType<ViewResult>(await _history.Index(TransactionType.Expense, wallet.WalletId,
            "food", "market", start, start.AddDays(1), TransactionSortOrder.AmountDescending, 1));
        var model = Assert.IsType<TransactionHistoryPageViewModel>(filtered.Model);
        Assert.Single(model.Items);
        Assert.Equal("Market", model.Items[0].Description);
        Assert.Equal(1, model.TotalCount);

        _history.ModelState.Clear();
        var page = Assert.IsType<ViewResult>(await _history.Index(null, wallet.WalletId, null, null,
            start, null, TransactionSortOrder.AmountAscending, 1));
        var pageModel = Assert.IsType<TransactionHistoryPageViewModel>(page.Model);
        Assert.Equal(20, pageModel.Items.Count);
        Assert.Equal(22, pageModel.TotalCount);
        Assert.Equal(100, pageModel.Items[0].AmountInCents);
        Assert.Equal(2, await _db.Transactions.CountAsync(t => t.Type == TransactionType.Income));

        _history.ModelState.Clear();
        var later = Assert.IsType<ViewResult>(await _history.Index(null, wallet.WalletId, null, null,
            start, null, TransactionSortOrder.DateDescending, 2));
        Assert.Equal(2, Assert.IsType<TransactionHistoryPageViewModel>(later.Model).Items.Count);

        _history.ModelState.Clear();
        var invalidRange = Assert.IsType<ViewResult>(await _history.Index(null, null, null, null,
            start.AddDays(1), start, TransactionSortOrder.DateDescending, 1));
        Assert.Empty(Assert.IsType<TransactionHistoryPageViewModel>(invalidRange.Model).Items);
        Assert.False(_history.ModelState.IsValid);
    }

    [Fact]
    public async Task Details_Returns_Record_And_NotFound_For_Missing_Id()
    {
        var wallet = (await _walletService.CreateAsync("Primary")).Data!;
        var transaction = (await _income.RecordAsync(wallet.WalletId, 2_500, "Pay")).Data!;
        var result = Assert.IsType<ViewResult>(await _history.Details(transaction.TransactionId));
        Assert.Equal("Primary", Assert.IsType<TransactionDetailsPageViewModel>(result.Model).Transaction.Wallet.Name);
        Assert.IsType<NotFoundResult>(await _history.Details(999));
    }

    [Fact]
    public async Task Report_Composes_Cashflow_Expense_Groups_Budget_Savings_And_Historical_Survival()
    {
        var wallet = (await _walletService.CreateAsync("Daily")).Data!;
        var other = (await _walletService.CreateAsync("Reserve")).Data!;
        var start = new DateTime(2026, 9, 1);
        var end = new DateTime(2026, 9, 30);
        Assert.True((await _income.RecordAsync(wallet.WalletId, 100_000, "Salary", transactionDate: start)).IsSuccess);
        Assert.True((await _income.RecordAsync(other.WalletId, 7_500, "Reserve funding", transactionDate: start)).IsSuccess);
        Assert.True((await _expense.RecordAsync(wallet.WalletId, 12_500, "Food", transactionDate: start)).IsSuccess);
        Assert.True((await _expense.RecordAsync(other.WalletId, 7_500, "Food", transactionDate: end)).IsSuccess);
        Assert.True((await _expense.RecordAsync(wallet.WalletId, 5_000, "Transport", transactionDate: end.AddDays(1))).IsSuccess);
        var budget = await _budget.CreateAsync("Food plan", "Food", 30_000, start, end);
        Assert.True(budget.IsSuccess);
        var goal = (await _savings.CreateGoalAsync("Emergency", 20_000)).Data!;
        Assert.True((await _savings.RecordContributionAsync(goal.SavingsGoal.SavingsGoalId, wallet.WalletId, 2_000)).IsSuccess);

        var result = Assert.IsType<ViewResult>(await _reports.Index(start, end));
        var model = Assert.IsType<FinancialReportViewModel>(result.Model);
        Assert.Equal(107_500, model.TotalIncomeInCents);
        Assert.Equal(20_000, model.TotalExpensesInCents);
        Assert.Equal(87_500, model.NetCashFlowInCents);
        Assert.Equal(20_000, Assert.Single(model.CategoryExpenses).AmountInCents);
        Assert.Equal(new long[] { 12_500, 7_500 }, model.WalletExpenses.Select(row => row.AmountInCents));
        Assert.Equal(20_000, Assert.Single(model.Budgets).SpentInCents);
        Assert.Equal(2_000, Assert.Single(model.SavingsGoals).ContributedInCents);
        Assert.NotNull(model.SurvivalEstimate);
        Assert.Equal(3, await _db.Transactions.CountAsync(t => t.Type == TransactionType.Expense));
        Assert.Equal(1, await _db.SavingsContributions.CountAsync());
    }

    [Fact]
    public async Task Full_Workflow_Keeps_Wallets_History_Budget_Savings_Report_And_Dashboard_Consistent()
    {
        var today = DateTime.Today;
        var daily = (await _walletService.CreateAsync("Daily spending")).Data!;
        var reserve = (await _walletService.CreateAsync("Reserve")).Data!;
        Assert.True((await _income.RecordAsync(daily.WalletId, 10_000, "Pay", transactionDate: today)).IsSuccess);
        Assert.True((await _income.RecordAsync(reserve.WalletId, 4_000, "Refund", transactionDate: today)).IsSuccess);
        Assert.True((await _expense.RecordAsync(daily.WalletId, 1_200, "Groceries", transactionDate: today)).IsSuccess);
        Assert.True((await _expense.RecordAsync(reserve.WalletId, 800, "Transport", transactionDate: today)).IsSuccess);

        var goal = (await _savings.CreateGoalAsync("Emergency", 2_000)).Data!;
        Assert.True((await _savings.RecordContributionAsync(goal.SavingsGoal.SavingsGoalId,
            daily.WalletId, 500, contributionDate: today)).IsSuccess);
        var budgetResult = await _budget.CreateAsync("Grocery limit", "Groceries", 1_500, today, today);
        Assert.True(budgetResult.IsSuccess);

        Assert.Equal(8_300, (await _walletService.GetByIdAsync(daily.WalletId)).Data!.BalanceInCents);
        Assert.Equal(3_200, (await _walletService.GetByIdAsync(reserve.WalletId)).Data!.BalanceInCents);

        var history = await NewHistoryService().GetHistoryAsync(new TransactionFilter
        {
            PageNumber = 1, PageSize = 20
        });
        Assert.True(history.IsSuccess);
        Assert.Equal(4, history.Data!.TotalCount);
        Assert.Equal(14_000, history.Data.Items.Where(row => row.Type == TransactionType.Income).Sum(row => row.AmountInCents));
        Assert.Equal(2_000, history.Data.Items.Where(row => row.Type == TransactionType.Expense).Sum(row => row.AmountInCents));

        var reportResult = Assert.IsType<ViewResult>(await _reports.Index(today, today));
        var report = Assert.IsType<FinancialReportViewModel>(reportResult.Model);
        Assert.Equal(14_000, report.TotalIncomeInCents);
        Assert.Equal(2_000, report.TotalExpensesInCents);
        Assert.Equal(12_000, report.NetCashFlowInCents);
        Assert.Equal(2_000, report.CategoryExpenses.Sum(row => row.AmountInCents));
        Assert.Equal(2_000, report.WalletExpenses.Sum(row => row.AmountInCents));
        var groceryBudget = Assert.Single(report.Budgets);
        Assert.Equal(1_200, groceryBudget.SpentInCents);
        Assert.Equal(300, groceryBudget.RemainingInCents);
        Assert.Equal(500, Assert.Single(report.SavingsGoals).ContributedInCents);
        Assert.Equal(4, await _db.Transactions.CountAsync());
        Assert.Equal(1, await _db.SavingsContributions.CountAsync());

        var dashboard = new DashboardService(_walletService, _income, _expense, _budget, _savings,
            NewHistoryService(), new FinancialReportService(_walletRepo, _transactionRepo,
                new SurvivalCalculationAlgorithm(), NullLogger<FinancialReportService>.Instance),
            NullLogger<DashboardService>.Instance);
        var dashboardResult = await dashboard.GetDashboardAsync(today, today);
        Assert.True(dashboardResult.IsSuccess);
        Assert.Equal(2, dashboardResult.Data!.WalletCount);
        Assert.Equal(11_500, dashboardResult.Data.TotalBalanceInCents);
        Assert.Equal(14_000, dashboardResult.Data.TotalIncomeInCents);
        Assert.Equal(2_000, dashboardResult.Data.TotalExpensesInCents);
        Assert.Equal(500, dashboardResult.Data.SavingsContributedInCents);
        Assert.Equal(2_000, dashboardResult.Data.SavingsTargetInCents);
        Assert.Single(dashboardResult.Data.ActiveBudgets);
        Assert.Equal(5.75m, dashboardResult.Data.SurvivalEstimate!.EstimatedSurvivalDays);
    }

    [Fact]
    public async Task Empty_Report_Is_Zero_Safe_And_Invalid_Range_Is_Rejected()
    {
        var start = new DateTime(2026, 10, 1);
        var end = start.AddDays(2);
        var result = Assert.IsType<ViewResult>(await _reports.Index(start, end));
        var model = Assert.IsType<FinancialReportViewModel>(result.Model);
        Assert.Equal(0, model.TotalIncomeInCents);
        Assert.Equal(0, model.TotalExpensesInCents);
        Assert.Equal(0, model.NetCashFlowInCents);
        Assert.Empty(model.CategoryExpenses);
        Assert.Empty(model.WalletExpenses);
        Assert.Empty(model.Budgets);
        Assert.Empty(model.SavingsGoals);

        _reports.ModelState.Clear();
        var invalid = Assert.IsType<ViewResult>(await _reports.Index(end, start));
        Assert.False(_reports.ModelState.IsValid);
        Assert.Equal(0, Assert.IsType<FinancialReportViewModel>(invalid.Model).TotalExpensesInCents);
    }

    private TransactionService NewHistoryService() => new(_transactionRepo, new TransactionList(), new TransactionStack(),
        new SearchingAlgorithm(), new SortingAlgorithm(), NullLogger<TransactionService>.Instance);

    private static void Configure(Controller controller) =>
        controller.ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext() };
}
