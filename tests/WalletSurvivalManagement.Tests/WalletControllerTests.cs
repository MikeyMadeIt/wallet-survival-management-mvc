using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using WalletSurvivalManagement.Web.Controllers;
using WalletSurvivalManagement.Web.Data;
using WalletSurvivalManagement.Web.Models;
using WalletSurvivalManagement.Web.Repositories.Implementations;
using WalletSurvivalManagement.Web.Services.Implementations;
using WalletSurvivalManagement.Web.ViewModels;
using Xunit;

namespace WalletSurvivalManagement.Tests;

public sealed class WalletControllerTests : IAsyncLifetime
{
    private SqliteConnection _connection = null!;
    private ApplicationDbContext _db = null!;
    private WalletController _controller = null!;

    public async Task InitializeAsync()
    {
        _connection = new SqliteConnection("Data Source=:memory:");
        await _connection.OpenAsync();
        _db = new ApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>().UseSqlite(_connection).Options);
        await _db.Database.EnsureCreatedAsync();
        _controller = new WalletController(new WalletService(new WalletRepository(_db), NullLogger<WalletService>.Instance),
            NullLogger<WalletController>.Instance);
        _controller.ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext() };
        _controller.TempData = new TempDataDictionary(_controller.HttpContext, new TestTempDataProvider());
    }

    public async Task DisposeAsync()
    {
        await _db.DisposeAsync();
        await _connection.DisposeAsync();
    }

    [Fact]
    public async Task Index_Returns_Wallets_And_Empty_State_Data()
    {
        var empty = Assert.IsType<ViewResult>(await _controller.Index(default));
        Assert.Empty(Assert.IsType<WalletIndexViewModel>(empty.Model).Wallets);

        await new WalletService(new WalletRepository(_db), NullLogger<WalletService>.Instance).CreateAsync("Cash");
        var populated = Assert.IsType<ViewResult>(await _controller.Index(default));
        var model = Assert.IsType<WalletIndexViewModel>(populated.Model);
        Assert.Single(model.Wallets);
        Assert.Equal("Cash", model.Wallets[0].Name);
    }

    [Fact]
    public async Task Create_Trims_Name_And_Rejects_Duplicate_And_Invalid_Inputs()
    {
        var created = Assert.IsType<RedirectToActionResult>(await _controller.Create(new CreateWalletInputModel { Name = "  Everyday  " }, default));
        Assert.Equal(nameof(WalletController.Details), created.ActionName);
        Assert.Equal("Everyday", (await _db.Wallets.SingleAsync()).Name);

        _controller.ModelState.Clear();
        var duplicate = Assert.IsType<ViewResult>(await _controller.Create(new CreateWalletInputModel { Name = " everyday " }, default));
        Assert.False(_controller.ModelState.IsValid);
        Assert.IsType<CreateWalletInputModel>(duplicate.Model);
        Assert.Equal(1, await _db.Wallets.CountAsync());

        _controller.ModelState.Clear();
        var invalid = Assert.IsType<ViewResult>(await _controller.Create(new CreateWalletInputModel { Name = "  " }, default));
        Assert.False(_controller.ModelState.IsValid);
        Assert.IsType<CreateWalletInputModel>(invalid.Model);
    }

    [Fact]
    public async Task Details_Returns_Wallet_And_NotFound_For_Invalid_Id()
    {
        var wallet = await CreateWalletAsync("Main");
        var details = Assert.IsType<ViewResult>(await _controller.Details(wallet.WalletId, default));
        Assert.Equal(wallet.WalletId, Assert.IsType<WalletDetailsViewModel>(details.Model).WalletId);
        Assert.IsType<NotFoundResult>(await _controller.Details(999, default));
    }

    [Fact]
    public async Task Edit_Changes_Only_Name_And_Preserves_Balance()
    {
        var wallet = await CreateWalletAsync("Main");
        wallet.BalanceInCents = 4321;
        await _db.SaveChangesAsync();
        var result = Assert.IsType<RedirectToActionResult>(await _controller.Edit(new EditWalletInputModel
        {
            WalletId = wallet.WalletId, Name = "  Travel  "
        }, default));
        Assert.Equal(nameof(WalletController.Details), result.ActionName);
        var saved = await _db.Wallets.AsNoTracking().SingleAsync();
        Assert.Equal("Travel", saved.Name);
        Assert.Equal(4321, saved.BalanceInCents);
    }

    [Fact]
    public async Task Delete_Removes_Empty_Wallet_And_Rejects_Wallet_With_History()
    {
        var empty = await CreateWalletAsync("Empty");
        Assert.IsType<ViewResult>(await _controller.Delete(empty.WalletId, default));
        var deleted = Assert.IsType<RedirectToActionResult>(await _controller.DeleteConfirmed(empty.WalletId, default));
        Assert.Equal(nameof(WalletController.Index), deleted.ActionName);
        Assert.False(await _db.Wallets.AnyAsync());

        var historical = await CreateWalletAsync("History");
        historical.BalanceInCents = 100;
        await _db.SaveChangesAsync();
        _db.Transactions.Add(new Transaction
        {
            WalletId = historical.WalletId, Type = TransactionType.Income, AmountInCents = 100,
            Category = "Pay", TransactionDate = DateTime.Today
        });
        await _db.SaveChangesAsync();
        var rejected = Assert.IsType<RedirectToActionResult>(await _controller.DeleteConfirmed(historical.WalletId, default));
        Assert.Equal(nameof(WalletController.Delete), rejected.ActionName);
        Assert.True(await _db.Wallets.AnyAsync(wallet => wallet.WalletId == historical.WalletId));
        Assert.Equal(100, (await _db.Wallets.AsNoTracking().SingleAsync()).BalanceInCents);
    }

    [Fact]
    public void Mutating_Post_Actions_Require_AntiForgery_Tokens()
    {
        Assert.NotNull(typeof(WalletController).GetMethod(nameof(WalletController.Create),
            [typeof(CreateWalletInputModel), typeof(CancellationToken)])!.GetCustomAttributes(typeof(ValidateAntiForgeryTokenAttribute), true).SingleOrDefault());
        Assert.NotNull(typeof(WalletController).GetMethod(nameof(WalletController.Edit),
            [typeof(EditWalletInputModel), typeof(CancellationToken)])!.GetCustomAttributes(typeof(ValidateAntiForgeryTokenAttribute), true).SingleOrDefault());
        var deletePost = typeof(WalletController).GetMethod(nameof(WalletController.DeleteConfirmed),
            [typeof(int), typeof(CancellationToken)])!;
        Assert.NotNull(deletePost.GetCustomAttributes(typeof(ValidateAntiForgeryTokenAttribute), true).SingleOrDefault());
        Assert.NotNull(deletePost.GetCustomAttributes(typeof(HttpPostAttribute), true).SingleOrDefault());
    }

    private async Task<Wallet> CreateWalletAsync(string name) =>
        (await new WalletService(new WalletRepository(_db), NullLogger<WalletService>.Instance).CreateAsync(name)).Data!;

    private sealed class TestTempDataProvider : ITempDataProvider
    {
        public IDictionary<string, object> LoadTempData(HttpContext context) => new Dictionary<string, object>();
        public void SaveTempData(HttpContext context, IDictionary<string, object> values) { }
    }
}
