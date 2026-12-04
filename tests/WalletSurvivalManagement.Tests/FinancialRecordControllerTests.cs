using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using WalletSurvivalManagement.Web.Algorithms;
using WalletSurvivalManagement.Web.Controllers;
using WalletSurvivalManagement.Web.Data;
using WalletSurvivalManagement.Web.DataStructures;
using WalletSurvivalManagement.Web.Models;
using WalletSurvivalManagement.Web.Repositories.Implementations;
using WalletSurvivalManagement.Web.Services.Implementations;
using WalletSurvivalManagement.Web.Services.Interfaces;
using WalletSurvivalManagement.Web.ViewModels;
using Xunit;

namespace WalletSurvivalManagement.Tests;

public sealed class FinancialRecordControllerTests : IAsyncLifetime
{
    private SqliteConnection _connection = null!;
    private ApplicationDbContext _db = null!;
    private WalletRepository _walletRepository = null!;
    private TransactionRepository _transactionRepository = null!;
    private WalletService _wallets = null!;
    private IncomeService _income = null!;
    private ExpenseService _expenses = null!;
    private TransactionService _history = null!;
    private IncomeController _incomeController = null!;
    private ExpenseController _expenseController = null!;

    public async Task InitializeAsync()
    {
        _connection = new SqliteConnection("Data Source=:memory:");
        await _connection.OpenAsync();
        _db = new ApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>().UseSqlite(_connection).Options);
        await _db.Database.EnsureCreatedAsync();
        _walletRepository = new WalletRepository(_db);
        _transactionRepository = new TransactionRepository(_db);
        _wallets = new WalletService(_walletRepository, NullLogger<WalletService>.Instance);
        _income = new IncomeService(_db, _walletRepository, _transactionRepository, NullLogger<IncomeService>.Instance);
        _expenses = new ExpenseService(_db, _walletRepository, _transactionRepository,
            new ExpenseGroupingAlgorithm(), NullLogger<ExpenseService>.Instance);
        _history = new TransactionService(_transactionRepository, new TransactionList(), new TransactionStack(),
            new SearchingAlgorithm(), new SortingAlgorithm(), NullLogger<TransactionService>.Instance);
        _incomeController = CreateIncomeController(_income);
        _expenseController = CreateExpenseController(_expenses);
    }

    public async Task DisposeAsync()
    {
        await _db.DisposeAsync();
        await _connection.DisposeAsync();
    }

    [Fact]
    public async Task Income_Index_Returns_Empty_State_And_Income_Only_History()
    {
        var empty = Assert.IsType<ViewResult>(await _incomeController.Index(null, null, null, 1, default));
        Assert.Empty(Assert.IsType<TransactionHistoryViewModel>(empty.Model).Items);

        var wallet = await CreateWalletAsync();
        Assert.True((await _income.RecordAsync(wallet.WalletId, 5_000, "Salary")).IsSuccess);
        Assert.True((await _expenses.RecordAsync(wallet.WalletId, 1_000, "Food")).IsSuccess);
        _incomeController.ModelState.Clear();
        var populated = Assert.IsType<ViewResult>(await _incomeController.Index(null, null, null, 1, default));
        var model = Assert.IsType<TransactionHistoryViewModel>(populated.Model);
        Assert.Single(model.Items);
        Assert.Equal("Salary", model.Items[0].Category);
        Assert.Equal("Primary wallet", model.Items[0].WalletName);
    }

    [Fact]
    public async Task Expense_Index_Returns_Empty_State_And_Expense_Only_History()
    {
        var empty = Assert.IsType<ViewResult>(await _expenseController.Index(null, null, null, 1, default));
        Assert.Empty(Assert.IsType<TransactionHistoryViewModel>(empty.Model).Items);

        var wallet = await CreateWalletAsync();
        Assert.True((await _income.RecordAsync(wallet.WalletId, 5_000, "Salary")).IsSuccess);
        Assert.True((await _expenses.RecordAsync(wallet.WalletId, 1_200, "Groceries")).IsSuccess);
        _expenseController.ModelState.Clear();
        var populated = Assert.IsType<ViewResult>(await _expenseController.Index(null, null, null, 1, default));
        var model = Assert.IsType<TransactionHistoryViewModel>(populated.Model);
        Assert.Single(model.Items);
        Assert.Equal("Groceries", model.Items[0].Category);
        Assert.Equal(1_200, model.Items[0].AmountInCents);
    }

    [Fact]
    public async Task Successful_Income_Creates_Transaction_And_Increases_Wallet_Balance()
    {
        var wallet = await CreateWalletAsync();
        var result = Assert.IsType<RedirectToActionResult>(await _incomeController.Create(ValidInput(wallet.WalletId, 12.34m, "Pay"), default));
        Assert.Equal(nameof(IncomeController.Details), result.ActionName);
        Assert.Equal(1_234, (await _wallets.GetByIdAsync(wallet.WalletId)).Data!.BalanceInCents);
        var transaction = await _db.Transactions.SingleAsync();
        Assert.Equal(TransactionType.Income, transaction.Type);
        Assert.Equal(1_234, transaction.AmountInCents);
        Assert.Equal("Pay", transaction.Category);
    }

    [Fact]
    public async Task Successful_Expense_Creates_Transaction_And_Reduces_Wallet_Balance()
    {
        var wallet = await CreateWalletAsync();
        Assert.True((await _income.RecordAsync(wallet.WalletId, 10_000, "Pay")).IsSuccess);
        var result = Assert.IsType<RedirectToActionResult>(await _expenseController.Create(ValidInput(wallet.WalletId, 35.75m, "Rent"), default));
        Assert.Equal(nameof(ExpenseController.Details), result.ActionName);
        Assert.Equal(6_425, (await _wallets.GetByIdAsync(wallet.WalletId)).Data!.BalanceInCents);
        var expense = await _db.Transactions.SingleAsync(transaction => transaction.Type == TransactionType.Expense);
        Assert.Equal(3_575, expense.AmountInCents);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(1.001)]
    [InlineData(92233720368547760d)]
    public async Task Invalid_Amount_Is_Rejected_Without_Changing_Balance_Or_History(decimal amount)
    {
        var wallet = await CreateWalletAsync();
        Assert.True((await _income.RecordAsync(wallet.WalletId, 2_000, "Pay")).IsSuccess);
        var before = await _db.Transactions.CountAsync();

        var result = Assert.IsType<ViewResult>(await _incomeController.Create(ValidInput(wallet.WalletId, amount, "Pay"), default));

        Assert.IsType<FinancialRecordFormViewModel>(result.Model);
        Assert.Equal(2_000, (await _wallets.GetByIdAsync(wallet.WalletId)).Data!.BalanceInCents);
        Assert.Equal(before, await _db.Transactions.CountAsync());
        Assert.False(_incomeController.ModelState.IsValid);
    }

    [Fact]
    public async Task Invalid_Wallet_Id_Does_Not_Create_Transaction_Or_Change_Any_Balance()
    {
        var result = Assert.IsType<ViewResult>(await _expenseController.Create(ValidInput(999, 1m, "Food"), default));
        Assert.IsType<FinancialRecordFormViewModel>(result.Model);
        Assert.Empty(await _db.Transactions.ToListAsync());
        Assert.Empty(await _db.Wallets.ToListAsync());
        Assert.NotEmpty(_expenseController.ModelState);
    }

    [Fact]
    public async Task Missing_Required_Fields_Are_Rejected_Without_Partial_Write()
    {
        var wallet = await CreateWalletAsync();
        var input = new FinancialRecordInputModel
        {
            WalletId = 0,
            AmountInPesos = 0m,
            Category = " ",
            TransactionDate = null
        };

        var result = Assert.IsType<ViewResult>(await _incomeController.Create(input, default));

        Assert.IsType<FinancialRecordFormViewModel>(result.Model);
        Assert.Empty(await _db.Transactions.ToListAsync());
        Assert.Equal(0, (await _wallets.GetByIdAsync(wallet.WalletId)).Data!.BalanceInCents);
        Assert.False(_incomeController.ModelState.IsValid);
    }

    [Fact]
    public async Task Insufficient_Funds_Leave_Balance_And_Transaction_History_Unchanged()
    {
        var wallet = await CreateWalletAsync();
        Assert.True((await _income.RecordAsync(wallet.WalletId, 500, "Pay")).IsSuccess);
        var before = await _db.Transactions.CountAsync();

        var result = Assert.IsType<ViewResult>(await _expenseController.Create(ValidInput(wallet.WalletId, 5.01m, "Food"), default));

        Assert.IsType<FinancialRecordFormViewModel>(result.Model);
        Assert.False(_expenseController.ModelState.IsValid);
        Assert.Contains(_expenseController.ModelState.SelectMany(entry => entry.Value!.Errors),
            error => error.ErrorMessage.Contains("available wallet balance", StringComparison.OrdinalIgnoreCase));
        Assert.Equal(500, (await _wallets.GetByIdAsync(wallet.WalletId)).Data!.BalanceInCents);
        Assert.Equal(before, await _db.Transactions.CountAsync());
    }

    [Fact]
    public async Task Details_Only_Returns_Matching_Record_Type_And_NotFound_For_Invalid_Id()
    {
        var wallet = await CreateWalletAsync();
        var income = (await _income.RecordAsync(wallet.WalletId, 1_000, "Pay")).Data!;

        var details = Assert.IsType<ViewResult>(await _incomeController.Details(income.TransactionId, default));
        Assert.Equal("Primary wallet", Assert.IsType<TransactionDetailsViewModel>(details.Model).WalletName);
        Assert.IsType<NotFoundResult>(await _incomeController.Details(999, default));
        Assert.IsType<NotFoundResult>(await _expenseController.Details(income.TransactionId, default));
    }

    [Fact]
    public async Task History_Category_And_Date_Filters_Use_Transaction_Service_Pagination()
    {
        var wallet = await CreateWalletAsync();
        var firstDate = new DateTime(2026, 4, 2);
        var lastDate = new DateTime(2026, 4, 5);
        Assert.True((await _income.RecordAsync(wallet.WalletId, 100, "Salary", transactionDate: firstDate)).IsSuccess);
        Assert.True((await _income.RecordAsync(wallet.WalletId, 200, "Gift", transactionDate: firstDate.AddDays(1))).IsSuccess);
        Assert.True((await _income.RecordAsync(wallet.WalletId, 300, "salary", transactionDate: lastDate)).IsSuccess);

        var result = Assert.IsType<ViewResult>(await _incomeController.Index("SALARY", firstDate, lastDate, 1, default));
        var model = Assert.IsType<TransactionHistoryViewModel>(result.Model);
        Assert.Equal(2, model.TotalCount);
        Assert.Equal(2, model.Items.Count);
        Assert.Equal(new long[] { 300, 100 }, model.Items.Select(item => item.AmountInCents));
    }

    [Fact]
    public async Task History_Uses_Transaction_Service_Page_Boundaries()
    {
        var wallet = await CreateWalletAsync();
        for (var index = 0; index < 21; index++)
        {
            Assert.True((await _income.RecordAsync(wallet.WalletId, 100, $"Source {index}")).IsSuccess);
        }

        var firstPage = Assert.IsType<ViewResult>(await _incomeController.Index(null, null, null, 1, default));
        var firstModel = Assert.IsType<TransactionHistoryViewModel>(firstPage.Model);
        Assert.Equal(21, firstModel.TotalCount);
        Assert.Equal(20, firstModel.Items.Count);
        Assert.True(firstModel.HasNextPage);

        _incomeController.ModelState.Clear();
        var lastPage = Assert.IsType<ViewResult>(await _incomeController.Index(null, null, null, 2, default));
        var lastModel = Assert.IsType<TransactionHistoryViewModel>(lastPage.Model);
        Assert.Single(lastModel.Items);
        Assert.False(lastModel.HasNextPage);
    }

    [Fact]
    public void Post_Operations_Require_AntiForgery_And_Transactions_Have_No_Delete_Action()
    {
        AssertAntiForgery(nameof(IncomeController.Create), typeof(FinancialRecordInputModel), typeof(CancellationToken));
        AssertAntiForgery(nameof(ExpenseController.Create), typeof(FinancialRecordInputModel), typeof(CancellationToken));
        Assert.DoesNotContain(typeof(IncomeController).GetMethods(), method => method.Name.Contains("Delete", StringComparison.OrdinalIgnoreCase));
        Assert.DoesNotContain(typeof(ExpenseController).GetMethods(), method => method.Name.Contains("Delete", StringComparison.OrdinalIgnoreCase));
    }

    private async Task<Wallet> CreateWalletAsync(string name = "Primary wallet") =>
        (await _wallets.CreateAsync(name)).Data!;

    private FinancialRecordInputModel ValidInput(int walletId, decimal amount, string category) => new()
    {
        WalletId = walletId,
        AmountInPesos = amount,
        Category = category,
        Description = "Controller test",
        TransactionDate = new DateTime(2026, 4, 2)
    };

    private IncomeController CreateIncomeController(IIncomeService income)
    {
        var controller = new IncomeController(income, _history, _wallets);
        ConfigureController(controller);
        return controller;
    }

    private ExpenseController CreateExpenseController(IExpenseService expenses)
    {
        var controller = new ExpenseController(expenses, _history, _wallets);
        ConfigureController(controller);
        return controller;
    }

    private static void ConfigureController(Controller controller)
    {
        controller.ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext() };
        controller.TempData = new TempDataDictionary(controller.HttpContext, new TestTempDataProvider());
    }

    private static void AssertAntiForgery(string actionName, params Type[] parameterTypes)
    {
        var method = typeof(FinancialRecordsControllerBase).GetMethod(actionName, parameterTypes)!;
        Assert.NotNull(method.GetCustomAttributes(typeof(ValidateAntiForgeryTokenAttribute), true).SingleOrDefault());
    }

    private sealed class TestTempDataProvider : ITempDataProvider
    {
        public IDictionary<string, object> LoadTempData(HttpContext context) => new Dictionary<string, object>();
        public void SaveTempData(HttpContext context, IDictionary<string, object> values) { }
    }
}
