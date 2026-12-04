using Microsoft.EntityFrameworkCore;
using WalletSurvivalManagement.Web.Data;
using WalletSurvivalManagement.Web.Repositories.Implementations;
using WalletSurvivalManagement.Web.Repositories.Interfaces;
using WalletSurvivalManagement.Web.Services.Implementations;
using WalletSurvivalManagement.Web.Services.Interfaces;
using WalletSurvivalManagement.Web.DataStructures;
using WalletSurvivalManagement.Web.Algorithms;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllersWithViews();

var appDataPath = Path.Combine(builder.Environment.ContentRootPath, "App_Data");
Directory.CreateDirectory(appDataPath);

var databasePath = Path.Combine(appDataPath, "wallet-survival-management.db");
builder.Services.AddDbContext<ApplicationDbContext>(options =>
    options.UseSqlite($"Data Source={databasePath}"));

builder.Services.AddScoped<IWalletRepository, WalletRepository>();
builder.Services.AddScoped<ITransactionRepository, TransactionRepository>();
builder.Services.AddScoped<IBudgetRepository, BudgetRepository>();
builder.Services.AddScoped<ISavingsGoalRepository, SavingsGoalRepository>();
builder.Services.AddScoped<ISavingsContributionRepository, SavingsContributionRepository>();

builder.Services.AddScoped<IWalletService, WalletService>();
builder.Services.AddScoped<IIncomeService, IncomeService>();
builder.Services.AddScoped<IExpenseService, ExpenseService>();
builder.Services.AddScoped<IBudgetService, BudgetService>();
builder.Services.AddScoped<ISavingsService, SavingsService>();
builder.Services.AddScoped<ITransactionService, TransactionService>();
builder.Services.AddScoped<IFinancialReportService, FinancialReportService>();
builder.Services.AddScoped<IDashboardService, DashboardService>();

builder.Services.AddTransient<TransactionList>();
builder.Services.AddTransient<TransactionStack>();
builder.Services.AddSingleton<SearchingAlgorithm>();
builder.Services.AddSingleton<SortingAlgorithm>();
builder.Services.AddSingleton<ExpenseGroupingAlgorithm>();
builder.Services.AddSingleton<BudgetCalculationAlgorithm>();
builder.Services.AddSingleton<SurvivalCalculationAlgorithm>();

var app = builder.Build();

// Apply pending schema changes before requests start. MigrateAsync preserves existing
// database contents and creates the SQLite schema when a Codespaces volume is fresh.
await using (var scope = app.Services.CreateAsyncScope())
{
    var database = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
    var startupLogger = scope.ServiceProvider.GetRequiredService<ILoggerFactory>()
        .CreateLogger("DatabaseStartup");
    try
    {
        await database.Database.MigrateAsync();
    }
    catch (Exception exception)
    {
        startupLogger.LogCritical(exception,
            "Database migrations could not be applied. The application will not accept requests.");
        throw;
    }
}

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    app.UseHsts();
}

app.UseHttpsRedirection();
app.UseStaticFiles();
app.UseRouting();

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Dashboard}/{action=Index}/{id?}");

app.Run();
