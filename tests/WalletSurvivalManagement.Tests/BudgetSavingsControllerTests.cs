using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using WalletSurvivalManagement.Web.Algorithms;
using WalletSurvivalManagement.Web.Controllers;
using WalletSurvivalManagement.Web.Data;
using WalletSurvivalManagement.Web.Models;
using WalletSurvivalManagement.Web.Repositories.Implementations;
using WalletSurvivalManagement.Web.Services.Implementations;
using WalletSurvivalManagement.Web.ViewModels;
using Xunit;

namespace WalletSurvivalManagement.Tests;

public sealed class BudgetSavingsControllerTests : IAsyncLifetime
{
    private SqliteConnection _connection = null!;
    private ApplicationDbContext _db = null!;
    private WalletRepository _wallets = null!;
    private BudgetService _budgetService = null!;
    private SavingsService _savingsService = null!;
    private BudgetController _budgetController = null!;
    private SavingsController _savingsController = null!;

    public async Task InitializeAsync()
    {
        _connection = new SqliteConnection("Data Source=:memory:");
        await _connection.OpenAsync();
        _db = new ApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>().UseSqlite(_connection).Options);
        await _db.Database.EnsureCreatedAsync();
        _wallets = new WalletRepository(_db);
        _budgetService = new BudgetService(new BudgetRepository(_db), new TransactionRepository(_db),
            new BudgetCalculationAlgorithm(), NullLogger<BudgetService>.Instance);
        _savingsService = new SavingsService(_db, _wallets, new SavingsGoalRepository(_db),
            new SavingsContributionRepository(_db), NullLogger<SavingsService>.Instance);
        _budgetController = new BudgetController(_budgetService, NullLogger<BudgetController>.Instance);
        _savingsController = new SavingsController(_savingsService,
            new WalletService(_wallets, NullLogger<WalletService>.Instance), NullLogger<SavingsController>.Instance);
        SetupController(_budgetController);
        SetupController(_savingsController);
    }

    public async Task DisposeAsync()
    {
        await _db.DisposeAsync();
        await _connection.DisposeAsync();
    }

    [Fact]
    public async Task Budget_Index_And_Create_Handle_Empty_And_Valid_Data()
    {
        var empty = Assert.IsType<ViewResult>(await _budgetController.Index(default));
        Assert.Empty(Assert.IsType<BudgetIndexViewModel>(empty.Model).Budgets);

        var response = Assert.IsType<RedirectToActionResult>(await _budgetController.Create(new BudgetInputModel
        {
            Name = "  Food plan ", Category = " Food ", AmountInPesos = 100m,
            StartDate = new DateTime(2026, 1, 1), EndDate = new DateTime(2026, 1, 31)
        }, default));
        Assert.Equal(nameof(BudgetController.Details), response.ActionName);
        var saved = await _db.Budgets.AsNoTracking().SingleAsync();
        Assert.Equal("Food plan", saved.Name);
        Assert.Equal("Food", saved.Category);
        Assert.Equal(10_000, saved.AmountLimitInCents);
    }

    [Fact]
    public async Task Budget_Rejects_Invalid_Amount_And_Date_Range_And_Uses_Inclusive_Expense_Dates()
    {
        var invalidAmount = Assert.IsType<ViewResult>(await _budgetController.Create(new BudgetInputModel
        {
            Name = "Plan", Category = "Food", AmountInPesos = 0m,
            StartDate = DateTime.Today, EndDate = DateTime.Today
        }, default));
        Assert.IsType<BudgetInputModel>(invalidAmount.Model);
        Assert.False(_budgetController.ModelState.IsValid);
        _budgetController.ModelState.Clear();

        await _budgetController.Create(new BudgetInputModel
        {
            Name = "Missing category", Category = " ", AmountInPesos = 10m,
            StartDate = DateTime.Today, EndDate = DateTime.Today
        }, default);
        Assert.False(_budgetController.ModelState.IsValid);
        Assert.Empty(await _db.Budgets.ToListAsync());
        _budgetController.ModelState.Clear();

        await _budgetController.Create(new BudgetInputModel
        {
            Name = "Bad range", Category = "Food", AmountInPesos = 100m,
            StartDate = new DateTime(2026, 2, 2), EndDate = new DateTime(2026, 2, 1)
        }, default);
        Assert.False(_budgetController.ModelState.IsValid);
        _budgetController.ModelState.Clear();

        var wallet = (await new WalletService(_wallets, NullLogger<WalletService>.Instance).CreateAsync("Daily")).Data!;
        Assert.True((await new IncomeService(_db, _wallets, new TransactionRepository(_db),
            NullLogger<IncomeService>.Instance).RecordAsync(wallet.WalletId, 20_000, "Pay")).IsSuccess);
        var expense = new ExpenseService(_db, _wallets, new TransactionRepository(_db),
            new ExpenseGroupingAlgorithm(), NullLogger<ExpenseService>.Instance);
        var start = new DateTime(2026, 3, 10);
        Assert.True((await expense.RecordAsync(wallet.WalletId, 1_000, "Food", transactionDate: start)).IsSuccess);
        Assert.True((await expense.RecordAsync(wallet.WalletId, 1_500, "Food", transactionDate: start.AddDays(2))).IsSuccess);
        Assert.True((await expense.RecordAsync(wallet.WalletId, 9_000, "Food", transactionDate: start.AddDays(3))).IsSuccess);
        var budget = (await _budgetService.CreateAsync("March food", "food", 2_000, start, start.AddDays(2))).Data!;
        var summary = (await _budgetService.GetByIdAsync(budget.BudgetId)).Data!;
        Assert.Equal(2_500, summary.SpentInCents);
        Assert.Equal(-500, summary.RemainingInCents);
        Assert.Equal(500, summary.OverBudgetInCents);
        Assert.Equal(125m, summary.UsagePercentage);
        Assert.IsType<NotFoundResult>(await _budgetController.Details(999, default));
    }

    [Fact]
    public async Task Budget_Edit_Changes_Budget_And_Delete_Uses_Service()
    {
        var budget = (await _budgetService.CreateAsync("Old", "Food", 5_000,
            DateTime.Today, DateTime.Today)).Data!;
        var edit = Assert.IsType<RedirectToActionResult>(await _budgetController.Edit(new EditBudgetInputModel
        {
            BudgetId = budget.BudgetId, Name = "New", Category = " Groceries ", AmountInPesos = 75m,
            StartDate = DateTime.Today.AddDays(-1), EndDate = DateTime.Today.AddDays(1)
        }, default));
        Assert.Equal(nameof(BudgetController.Details), edit.ActionName);
        var saved = await _db.Budgets.AsNoTracking().SingleAsync();
        Assert.Equal("Groceries", saved.Category);
        Assert.Equal(7_500, saved.AmountLimitInCents);
        Assert.IsType<ViewResult>(await _budgetController.Delete(budget.BudgetId, default));
        Assert.IsType<RedirectToActionResult>(await _budgetController.DeleteConfirmed(budget.BudgetId, default));
        Assert.Empty(await _db.Budgets.ToListAsync());
    }

    [Fact]
    public async Task Savings_Goal_Contribution_Updates_Wallet_And_Progress_Atomically()
    {
        var empty = Assert.IsType<ViewResult>(await _savingsController.Index(default));
        Assert.Empty(Assert.IsType<SavingsIndexViewModel>(empty.Model).Goals);
        var wallet = (await new WalletService(_wallets, NullLogger<WalletService>.Instance).CreateAsync("Daily")).Data!;
        Assert.True((await new IncomeService(_db, _wallets, new TransactionRepository(_db),
            NullLogger<IncomeService>.Instance).RecordAsync(wallet.WalletId, 5_000, "Pay")).IsSuccess);
        var created = Assert.IsType<RedirectToActionResult>(await _savingsController.Create(new SavingsGoalInputModel
        {
            Name = "  Emergency ", TargetAmountInPesos = 20m, TargetDate = DateTime.Today.AddDays(30)
        }, default));
        Assert.Equal(nameof(SavingsController.Details), created.ActionName);
        var goalId = (await _db.SavingsGoals.SingleAsync()).SavingsGoalId;
        var contribution = Assert.IsType<RedirectToActionResult>(await _savingsController.Contribution(goalId,
            new RecordSavingsContributionInputModel { WalletId = wallet.WalletId, AmountInPesos = 20m,
                ContributionDate = DateTime.Today, Description = "Transfer" }, default));
        Assert.Equal(nameof(SavingsController.Details), contribution.ActionName);
        Assert.Equal(3_000, (await _db.Wallets.AsNoTracking().SingleAsync()).BalanceInCents);
        var progress = (await _savingsService.GetGoalAsync(goalId)).Data!;
        Assert.Equal(2_000, progress.ContributedInCents);
        Assert.Equal(0, progress.RemainingInCents);
        var completedContribution = Assert.IsType<RedirectToActionResult>(
            await _savingsController.Contribution(goalId, default));
        Assert.Equal(nameof(SavingsController.Details), completedContribution.ActionName);
        Assert.Equal("This savings goal is complete and cannot receive additional contributions.",
            _savingsController.TempData["ErrorMessage"]);
        Assert.IsType<NotFoundResult>(await _savingsController.Details(999, default));
        Assert.Equal(1, await _db.SavingsContributions.CountAsync());
        Assert.Equal(1, await _db.Transactions.CountAsync(transaction => transaction.Type == TransactionType.Income));
        Assert.Equal(0, await _db.Transactions.CountAsync(transaction => transaction.Type == TransactionType.Expense));
    }

    [Fact]
    public async Task Savings_Rejects_Invalid_Wallet_Insufficient_Funds_And_OverGoal_Without_Changes()
    {
        var wallet = (await new WalletService(_wallets, NullLogger<WalletService>.Instance).CreateAsync("Empty")).Data!;
        var goal = (await _savingsService.CreateGoalAsync("Target", 1_000)).Data!;
        var id = goal.SavingsGoal.SavingsGoalId;
        var invalidAmount = Assert.IsType<ViewResult>(await _savingsController.Contribution(id,
            new RecordSavingsContributionInputModel { WalletId = wallet.WalletId, AmountInPesos = 0m,
                ContributionDate = DateTime.Today }, default));
        Assert.False(_savingsController.ModelState.IsValid);
        Assert.IsType<SavingsContributionFormViewModel>(invalidAmount.Model);
        Assert.Empty(await _db.SavingsContributions.ToListAsync());
        _savingsController.ModelState.Clear();
        var badWallet = Assert.IsType<ViewResult>(await _savingsController.Contribution(id,
            new RecordSavingsContributionInputModel { WalletId = 999, AmountInPesos = 1m,
                ContributionDate = DateTime.Today }, default));
        Assert.False(_savingsController.ModelState.IsValid);
        Assert.IsType<SavingsContributionFormViewModel>(badWallet.Model);
        _savingsController.ModelState.Clear();
        var insufficient = Assert.IsType<ViewResult>(await _savingsController.Contribution(id,
            new RecordSavingsContributionInputModel { WalletId = wallet.WalletId, AmountInPesos = 1m,
                ContributionDate = DateTime.Today }, default));
        Assert.False(_savingsController.ModelState.IsValid);
        Assert.IsType<SavingsContributionFormViewModel>(insufficient.Model);
        Assert.Equal(0, (await _db.Wallets.AsNoTracking().SingleAsync()).BalanceInCents);
        Assert.Empty(await _db.SavingsContributions.ToListAsync());

        Assert.True((await new IncomeService(_db, _wallets, new TransactionRepository(_db),
            NullLogger<IncomeService>.Instance).RecordAsync(wallet.WalletId, 2_000, "Pay")).IsSuccess);
        var overGoal = await _savingsService.RecordContributionAsync(id, wallet.WalletId, 1_001);
        Assert.False(overGoal.IsSuccess);
        Assert.Equal(2_000, (await _db.Wallets.AsNoTracking().SingleAsync()).BalanceInCents);
        Assert.Empty(await _db.SavingsContributions.ToListAsync());
        var exact = await _savingsService.RecordContributionAsync(id, wallet.WalletId, 1_000);
        Assert.True(exact.IsSuccess);
        var extra = await _savingsService.RecordContributionAsync(id, wallet.WalletId, 1);
        Assert.False(extra.IsSuccess);
        Assert.Equal(1_000, (await _db.Wallets.AsNoTracking().SingleAsync()).BalanceInCents);
        Assert.Single(await _db.SavingsContributions.ToListAsync());
    }

    [Fact]
    public async Task Savings_Edit_And_Delete_Respect_Contribution_Restriction()
    {
        var wallet = (await new WalletService(_wallets, NullLogger<WalletService>.Instance).CreateAsync("Daily")).Data!;
        var goal = (await _savingsService.CreateGoalAsync("Initial", 5_000)).Data!;
        var id = goal.SavingsGoal.SavingsGoalId;
        Assert.IsType<ViewResult>(await _savingsController.Edit(id, default));
        var edited = Assert.IsType<RedirectToActionResult>(await _savingsController.Edit(new EditSavingsGoalInputModel
        {
            SavingsGoalId = id, Name = "Renamed", TargetAmountInPesos = 75m
        }, default));
        Assert.Equal(nameof(SavingsController.Details), edited.ActionName);
        Assert.Equal("Renamed", (await _db.SavingsGoals.AsNoTracking().SingleAsync()).Name);
        Assert.IsType<ViewResult>(await _savingsController.Delete(id, default));
        Assert.IsType<RedirectToActionResult>(await _savingsController.DeleteConfirmed(id, default));
        Assert.False(await _db.SavingsGoals.AnyAsync());

        var historical = (await _savingsService.CreateGoalAsync("History", 5_000)).Data!;
        var historicalId = historical.SavingsGoal.SavingsGoalId;
        await new IncomeService(_db, _wallets, new TransactionRepository(_db), NullLogger<IncomeService>.Instance)
            .RecordAsync(wallet.WalletId, 1_000, "Pay");
        Assert.True((await _savingsService.RecordContributionAsync(historicalId, wallet.WalletId, 500)).IsSuccess);
        var rejected = Assert.IsType<RedirectToActionResult>(await _savingsController.DeleteConfirmed(historicalId, default));
        Assert.Equal(nameof(SavingsController.Delete), rejected.ActionName);
        Assert.True(await _db.SavingsGoals.AnyAsync(item => item.SavingsGoalId == historicalId));
        Assert.Single(await _db.SavingsContributions.ToListAsync());
    }

    [Fact]
    public void Mutating_Actions_Require_AntiForgery()
    {
        AssertPostHasAntiForgery(typeof(BudgetController), nameof(BudgetController.Create), typeof(BudgetInputModel), typeof(CancellationToken));
        AssertPostHasAntiForgery(typeof(BudgetController), nameof(BudgetController.Edit), typeof(EditBudgetInputModel), typeof(CancellationToken));
        AssertPostHasAntiForgery(typeof(BudgetController), nameof(BudgetController.DeleteConfirmed), typeof(int), typeof(CancellationToken));
        AssertPostHasAntiForgery(typeof(SavingsController), nameof(SavingsController.Create), typeof(SavingsGoalInputModel), typeof(CancellationToken));
        AssertPostHasAntiForgery(typeof(SavingsController), nameof(SavingsController.Edit), typeof(EditSavingsGoalInputModel), typeof(CancellationToken));
        AssertPostHasAntiForgery(typeof(SavingsController), nameof(SavingsController.Contribution), typeof(int), typeof(RecordSavingsContributionInputModel), typeof(CancellationToken));
        AssertPostHasAntiForgery(typeof(SavingsController), nameof(SavingsController.DeleteConfirmed), typeof(int), typeof(CancellationToken));
    }

    private static void AssertPostHasAntiForgery(Type controller, string action, params Type[] signature) =>
        Assert.NotNull(controller.GetMethod(action, signature)!
            .GetCustomAttributes(typeof(ValidateAntiForgeryTokenAttribute), true).SingleOrDefault());

    private static void SetupController(Controller controller)
    {
        controller.ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext() };
        controller.TempData = new TempDataDictionary(controller.HttpContext, new TestTempDataProvider());
    }

    private sealed class TestTempDataProvider : ITempDataProvider
    {
        public IDictionary<string, object> LoadTempData(HttpContext context) => new Dictionary<string, object>();
        public void SaveTempData(HttpContext context, IDictionary<string, object> values) { }
    }
}
