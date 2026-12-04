using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using WalletSurvivalManagement.Web.Data;
using WalletSurvivalManagement.Web.Models;
using WalletSurvivalManagement.Web.Repositories.Implementations;
using WalletSurvivalManagement.Web.Repositories.Interfaces;
using WalletSurvivalManagement.Web.Services.Implementations;
using WalletSurvivalManagement.Web.Algorithms;
using WalletSurvivalManagement.Web.DataStructures;
using Xunit;

namespace WalletSurvivalManagement.Tests;

public sealed class FinancialServicesTests : IAsyncLifetime
{
    private SqliteConnection _connection = null!;
    private ApplicationDbContext _db = null!;
    private WalletRepository _wallets = null!;
    private TransactionRepository _transactions = null!;
    private SavingsGoalRepository _goals = null!;
    private SavingsContributionRepository _contributions = null!;
    private BudgetRepository _budgets = null!;

    public async Task InitializeAsync()
    {
        _connection = new SqliteConnection("Data Source=:memory:");
        await _connection.OpenAsync();
        _db = new ApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>().UseSqlite(_connection).Options);
        await _db.Database.EnsureCreatedAsync();
        _wallets = new WalletRepository(_db);
        _transactions = new TransactionRepository(_db);
        _goals = new SavingsGoalRepository(_db);
        _contributions = new SavingsContributionRepository(_db);
        _budgets = new BudgetRepository(_db);
    }

    public async Task DisposeAsync()
    {
        await _db.DisposeAsync();
        await _connection.DisposeAsync();
    }

    [Fact]
    public async Task Wallet_Create_Update_And_History_Prevents_Delete()
    {
        var service = new WalletService(_wallets, NullLogger<WalletService>.Instance);
        var created = await service.CreateAsync("  Daily  ");
        Assert.True(created.IsSuccess);
        Assert.Equal("Daily", created.Data!.Name);
        Assert.True((await service.UpdateNameAsync(created.Data.WalletId, "Main")).IsSuccess);

        var income = NewIncomeService();
        Assert.True((await income.RecordAsync(created.Data.WalletId, 500, "Pay")).IsSuccess);
        var deleted = await service.DeleteAsync(created.Data.WalletId);
        Assert.False(deleted.IsSuccess);
        Assert.Equal(500, (await _wallets.GetByIdAsync(created.Data.WalletId))!.BalanceInCents);
    }

    [Fact]
    public async Task Income_And_Expense_Adjust_Balance_And_Reject_Invalid_Or_Excessive_Amounts()
    {
        var wallet = await CreateWalletAsync();
        var income = NewIncomeService();
        var expense = NewExpenseService();
        Assert.False((await income.RecordAsync(wallet.WalletId, 0, "Pay")).IsSuccess);
        Assert.True((await income.RecordAsync(wallet.WalletId, 10_000, "Pay")).IsSuccess);
        Assert.False((await expense.RecordAsync(wallet.WalletId, 10_001, "Rent")).IsSuccess);
        Assert.False((await expense.RecordAsync(wallet.WalletId, 100, " ")).IsSuccess);
        Assert.Equal(10_000, (await _wallets.GetByIdAsync(wallet.WalletId))!.BalanceInCents);
        Assert.True((await expense.RecordAsync(wallet.WalletId, 1_250, "Rent")).IsSuccess);
        Assert.Equal(8_750, (await _wallets.GetByIdAsync(wallet.WalletId))!.BalanceInCents);
    }

    [Fact]
    public async Task Savings_Contribution_Deducts_Wallet_Without_Creating_Expense()
    {
        var wallet = await CreateWalletAsync();
        Assert.True((await NewIncomeService().RecordAsync(wallet.WalletId, 2_000, "Pay")).IsSuccess);
        var savings = NewSavingsService();
        var goal = await savings.CreateGoalAsync("Emergency", 5_000);
        Assert.True(goal.IsSuccess);
        var contribution = await savings.RecordContributionAsync(goal.Data!.SavingsGoal.SavingsGoalId, wallet.WalletId, 700);
        Assert.True(contribution.IsSuccess);
        Assert.Equal(1_300, (await _wallets.GetByIdAsync(wallet.WalletId))!.BalanceInCents);
        Assert.Equal(1, await _db.SavingsContributions.CountAsync());
        Assert.Equal(1, await _db.Transactions.CountAsync(t => t.Type == TransactionType.Income));
        Assert.Equal(0, await _db.Transactions.CountAsync(t => t.Type == TransactionType.Expense));
        Assert.False((await savings.DeleteGoalAsync(goal.Data.SavingsGoal.SavingsGoalId)).IsSuccess);
    }

    [Fact]
    public async Task Budget_And_Transaction_Filters_Use_Expense_Category_And_Date()
    {
        var wallet = await CreateWalletAsync();
        var expense = NewExpenseService();
        var date = new DateTime(2026, 5, 10);
        Assert.True((await NewIncomeService().RecordAsync(wallet.WalletId, 10_000, "Pay")).IsSuccess);
        Assert.True((await expense.RecordAsync(wallet.WalletId, 1_000, "Food", transactionDate: date)).IsSuccess);
        Assert.True((await expense.RecordAsync(wallet.WalletId, 2_000, "food", transactionDate: date.AddDays(1))).IsSuccess);
        Assert.True((await expense.RecordAsync(wallet.WalletId, 3_000, "Food", transactionDate: date.AddMonths(-1))).IsSuccess);
        var budgetService = new BudgetService(_budgets, _transactions, new BudgetCalculationAlgorithm(), NullLogger<BudgetService>.Instance);
        var budget = await budgetService.CreateAsync("May food", "FOOD", 5_000, date, date.AddDays(1));
        Assert.True(budget.IsSuccess);
        var summary = await budgetService.GetByIdAsync(budget.Data!.BudgetId);
        Assert.Equal(3_000, summary.Data!.SpentInCents);
        Assert.Equal(2_000, summary.Data.RemainingInCents);
        Assert.Equal(60m, summary.Data.UsagePercentage);

        var history = NewTransactionService();
        var page = await history.GetHistoryAsync(new TransactionFilter { Type = TransactionType.Expense, WalletId = wallet.WalletId, Category = "food", StartDate = date, EndDate = date.AddDays(1) });
        Assert.True(page.IsSuccess);
        Assert.Equal(2, page.Data!.TotalCount);
    }

    [Fact]
    public async Task Failed_Financial_Operation_Does_Not_Partially_Write()
    {
        var wallet = await CreateWalletAsync();
        var result = await NewExpenseService().RecordAsync(wallet.WalletId, 1, "Rent");
        Assert.False(result.IsSuccess);
        Assert.Empty(await _db.Transactions.ToListAsync());
        Assert.Equal(0, (await _wallets.GetByIdAsync(wallet.WalletId))!.BalanceInCents);
    }

    [Fact]
    public async Task Database_Failure_After_Transaction_Insert_Rolls_Back_Transaction_And_Balance()
    {
        var wallet = await CreateWalletAsync();
        var service = new IncomeService(_db, new FailingUpdateWalletRepository(_wallets), _transactions,
            NullLogger<IncomeService>.Instance);

        var result = await service.RecordAsync(wallet.WalletId, 1_000, "Pay");

        Assert.False(result.IsSuccess);
        Assert.Empty(await _db.Transactions.ToListAsync());
        Assert.Equal(0, (await _wallets.GetByIdAsync(wallet.WalletId))!.BalanceInCents);
    }

    [Fact]
    public async Task TransactionService_Uses_Collection_Search_Sort_And_Recent_Stack()
    {
        var wallet = await CreateWalletAsync();
        var income = NewIncomeService();
        var expense = NewExpenseService();
        Assert.True((await income.RecordAsync(wallet.WalletId, 10_000, "Salary")).IsSuccess);
        Assert.True((await expense.RecordAsync(wallet.WalletId, 1_200, "Food", "Market run")).IsSuccess);
        Assert.True((await expense.RecordAsync(wallet.WalletId, 800, "Travel", "Bus fare")).IsSuccess);
        var service = NewTransactionService();

        var sorted = await service.SortHistoryAsync(new TransactionFilter(), TransactionSortOrder.AmountAscending);
        Assert.True(sorted.IsSuccess);
        Assert.Equal(new long[] { 800, 1_200, 10_000 }, sorted.Data!.Select(t => t.AmountInCents));
        var search = await service.SearchByKeywordAsync("MARKET", new TransactionFilter { Type = TransactionType.Expense });
        Assert.Single(search.Data!);
        Assert.Equal("Food", search.Data![0].Category);
        var latest = await service.GetRecentActivityAsync(2);
        Assert.Equal(new long[] { 800, 1_200 }, latest.Data!.Select(t => t.AmountInCents));
    }

    [Fact]
    public async Task ExpenseService_Groups_Persisted_Expenses_And_Excludes_Income()
    {
        var wallet = await CreateWalletAsync();
        Assert.True((await NewIncomeService().RecordAsync(wallet.WalletId, 5_000, "Food")).IsSuccess);
        var expenses = NewExpenseService();
        Assert.True((await expenses.RecordAsync(wallet.WalletId, 300, " Food ")).IsSuccess);
        Assert.True((await expenses.RecordAsync(wallet.WalletId, 200, "food")).IsSuccess);

        var totals = await expenses.GetCategoryTotalsAsync();
        Assert.True(totals.IsSuccess);
        Assert.Equal(500, totals.Data!["FOOD"]);
        Assert.Single(totals.Data);
    }

    [Fact]
    public async Task FinancialReportService_Uses_Explicit_Observation_Window()
    {
        var wallet = await CreateWalletAsync();
        Assert.True((await NewIncomeService().RecordAsync(wallet.WalletId, 10_000, "Pay")).IsSuccess);
        Assert.True((await NewExpenseService().RecordAsync(wallet.WalletId, 3_000, "Bills",
            transactionDate: new DateTime(2026, 4, 2))).IsSuccess);
        var service = new FinancialReportService(_wallets, _transactions, new SurvivalCalculationAlgorithm(),
            NullLogger<FinancialReportService>.Instance);

        var result = await service.EstimateSurvivalAsync(wallet.WalletId, new DateTime(2026, 4, 1), new DateTime(2026, 4, 3));

        Assert.True(result.IsSuccess);
        Assert.Equal(3, result.Data!.ObservationDays);
        Assert.Equal(1_000m, result.Data.AverageDailyExpenseInCents);
        Assert.Equal(7m, result.Data.EstimatedSurvivalDays);
    }

    [Fact]
    public async Task DashboardService_Returns_Zero_Summaries_And_Empty_Collections_For_Empty_Database()
    {
        var day = DateTime.Today;
        var result = await NewDashboardService().GetDashboardAsync(day, day);

        Assert.True(result.IsSuccess);
        Assert.Equal(0, result.Data!.TotalBalanceInCents);
        Assert.Equal(0, result.Data.TotalIncomeInCents);
        Assert.Equal(0, result.Data.TotalExpensesInCents);
        Assert.Equal(0, result.Data.WalletCount);
        Assert.Empty(result.Data.Wallets);
        Assert.Empty(result.Data.ActiveBudgets);
        Assert.Empty(result.Data.SavingsGoals);
        Assert.Empty(result.Data.RecentTransactions);
        Assert.Null(result.Data.SurvivalEstimate);
    }

    [Fact]
    public async Task DashboardService_Aggregates_Populated_Data_From_Financial_Services()
    {
        var today = DateTime.Today;
        var wallet = await CreateWalletAsync();
        Assert.True((await NewIncomeService().RecordAsync(wallet.WalletId, 10_000, "Pay", transactionDate: today)).IsSuccess);
        Assert.True((await NewExpenseService().RecordAsync(wallet.WalletId, 1_000, "Food", transactionDate: today)).IsSuccess);
        var savings = NewSavingsService();
        var goal = await savings.CreateGoalAsync("Emergency fund", 2_000);
        Assert.True(goal.IsSuccess);
        Assert.True((await savings.RecordContributionAsync(goal.Data!.SavingsGoal.SavingsGoalId, wallet.WalletId, 500,
            contributionDate: today)).IsSuccess);
        Assert.True((await new BudgetService(_budgets, _transactions, new BudgetCalculationAlgorithm(), NullLogger<BudgetService>.Instance)
            .CreateAsync("Food plan", "Food", 2_000, today, today)).IsSuccess);

        var result = await NewDashboardService().GetDashboardAsync(today, today);

        Assert.True(result.IsSuccess);
        Assert.Equal(8_500, result.Data!.TotalBalanceInCents);
        Assert.Equal(10_000, result.Data.TotalIncomeInCents);
        Assert.Equal(1_000, result.Data.TotalExpensesInCents);
        Assert.Equal(1, result.Data.WalletCount);
        Assert.Equal(500, result.Data.SavingsContributedInCents);
        Assert.Equal(2_000, result.Data.SavingsTargetInCents);
        Assert.Single(result.Data.ActiveBudgets);
        Assert.Equal(1, result.Data.RecentTransactions.Count(t => t.Type == TransactionType.Income));
        Assert.Equal(1, result.Data.RecentTransactions.Count(t => t.Type == TransactionType.Expense));
        Assert.Equal(8.5m, result.Data.SurvivalEstimate!.EstimatedSurvivalDays);
    }

    private async Task<Wallet> CreateWalletAsync() =>
        (await new WalletService(_wallets, NullLogger<WalletService>.Instance).CreateAsync("Test wallet")).Data!;

    private IncomeService NewIncomeService() => new(_db, _wallets, _transactions, NullLogger<IncomeService>.Instance);
    private ExpenseService NewExpenseService() => new(_db, _wallets, _transactions,
        new ExpenseGroupingAlgorithm(), NullLogger<ExpenseService>.Instance);
    private SavingsService NewSavingsService() => new(_db, _wallets, _goals, _contributions, NullLogger<SavingsService>.Instance);
    private TransactionService NewTransactionService() => new(_transactions, new TransactionList(), new TransactionStack(),
        new SearchingAlgorithm(), new SortingAlgorithm(), NullLogger<TransactionService>.Instance);
    private DashboardService NewDashboardService() => new(
        new WalletService(_wallets, NullLogger<WalletService>.Instance),
        NewIncomeService(), NewExpenseService(),
        new BudgetService(_budgets, _transactions, new BudgetCalculationAlgorithm(), NullLogger<BudgetService>.Instance),
        NewSavingsService(), NewTransactionService(),
        new FinancialReportService(_wallets, _transactions, new SurvivalCalculationAlgorithm(), NullLogger<FinancialReportService>.Instance),
        NullLogger<DashboardService>.Instance);

    private sealed class FailingUpdateWalletRepository(IWalletRepository inner) : IWalletRepository
    {
        public Task<IReadOnlyList<Wallet>> GetAllAsync(CancellationToken ct = default) => inner.GetAllAsync(ct);
        public Task<Wallet?> GetByIdAsync(int id, CancellationToken ct = default) => inner.GetByIdAsync(id, ct);
        public Task<Wallet?> GetByIdForUpdateAsync(int id, CancellationToken ct = default) => inner.GetByIdForUpdateAsync(id, ct);
        public Task<bool> NameExistsAsync(string name, int? excludingWalletId = null, CancellationToken ct = default) => inner.NameExistsAsync(name, excludingWalletId, ct);
        public Task<bool> HasFinancialHistoryAsync(int id, CancellationToken ct = default) => inner.HasFinancialHistoryAsync(id, ct);
        public Task AddAsync(Wallet wallet, CancellationToken ct = default) => inner.AddAsync(wallet, ct);
        public Task UpdateAsync(Wallet wallet, CancellationToken ct = default) => throw new InvalidOperationException("Simulated failure after transaction insert.");
        public Task DeleteAsync(Wallet wallet, CancellationToken ct = default) => inner.DeleteAsync(wallet, ct);
    }
}
