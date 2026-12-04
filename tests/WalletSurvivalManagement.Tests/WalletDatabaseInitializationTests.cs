using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using WalletSurvivalManagement.Web.Controllers;
using WalletSurvivalManagement.Web.Data;
using WalletSurvivalManagement.Web.Repositories.Implementations;
using WalletSurvivalManagement.Web.Services.Implementations;
using WalletSurvivalManagement.Web.ViewModels;
using Xunit;

namespace WalletSurvivalManagement.Tests;

public sealed class WalletDatabaseInitializationTests
{
    [Fact]
    public async Task FreshDatabase_IsMigrated_AndExistingWalletDataSurvivesSubsequentStartupMigration()
    {
        var path = Path.Combine(Path.GetTempPath(), $"wallet-startup-{Guid.NewGuid():N}.db");
        try
        {
            var options = new DbContextOptionsBuilder<ApplicationDbContext>()
                .UseSqlite($"Data Source={path}")
                .Options;

            int walletId;
            await using (var database = new ApplicationDbContext(options))
            {
                await database.Database.MigrateAsync();
                var wallets = new WalletService(new WalletRepository(database),
                    Microsoft.Extensions.Logging.Abstractions.NullLogger<WalletService>.Instance);
                var created = await wallets.CreateAsync("Codespaces wallet");
                Assert.True(created.IsSuccess);
                walletId = created.Data!.WalletId;
            }

            await using (var database = new ApplicationDbContext(options))
            {
                await database.Database.MigrateAsync();
                var wallets = new WalletService(new WalletRepository(database),
                    Microsoft.Extensions.Logging.Abstractions.NullLogger<WalletService>.Instance);
                var existing = await wallets.GetByIdAsync(walletId);
                Assert.True(existing.IsSuccess);
                Assert.Equal("Codespaces wallet", existing.Data!.Name);
                Assert.Equal(0, existing.Data.BalanceInCents);
            }
        }
        finally
        {
            SqliteConnection.ClearAllPools();
            if (File.Exists(path)) File.Delete(path);
        }
    }

    [Fact]
    public async Task MissingWalletTable_IsLoggedAndDashboardDoesNotReportAValidEmptyState()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        var options = new DbContextOptionsBuilder<ApplicationDbContext>().UseSqlite(connection).Options;
        await using var database = new ApplicationDbContext(options);
        using var loggerProvider = new RecordingLoggerProvider();
        using var loggerFactory = LoggerFactory.Create(builder => builder.AddProvider(loggerProvider));
        var walletService = new WalletService(new WalletRepository(database),
            loggerFactory.CreateLogger<WalletService>());

        var walletResult = await walletService.GetAllAsync();
        Assert.False(walletResult.IsSuccess);
        Assert.Equal("The wallet operation could not be completed.", walletResult.Message);
        Assert.Contains(loggerProvider.Entries, entry => entry.Message.Contains("GetAllAsync", StringComparison.Ordinal)
            && entry.Exception is SqliteException sqlException
            && sqlException.Message.Contains("no such table", StringComparison.OrdinalIgnoreCase));

        var dashboardService = new DashboardService(walletService, null!, null!, null!, null!, null!, null!,
            Microsoft.Extensions.Logging.Abstractions.NullLogger<DashboardService>.Instance);
        var controller = new DashboardController(dashboardService,
            Microsoft.Extensions.Logging.Abstractions.NullLogger<DashboardController>.Instance)
        {
            ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext() }
        };

        var response = Assert.IsType<ViewResult>(await controller.Index(null, null, default));
        var model = Assert.IsType<DashboardViewModel>(response.Model);
        Assert.False(model.IsAvailable);
        Assert.Empty(model.Wallets);
        Assert.False(string.IsNullOrWhiteSpace(model.ErrorMessage));

        var walletController = new WalletController(walletService,
            Microsoft.Extensions.Logging.Abstractions.NullLogger<WalletController>.Instance)
        {
            ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext() }
        };
        var walletsResponse = Assert.IsType<ViewResult>(await walletController.Index(default));
        var walletsModel = Assert.IsType<WalletIndexViewModel>(walletsResponse.Model);
        Assert.Empty(walletsModel.Wallets);
        Assert.False(string.IsNullOrWhiteSpace(walletsModel.ErrorMessage));
    }

    private sealed class RecordingLoggerProvider : ILoggerProvider
    {
        public List<LogEntry> Entries { get; } = [];
        public ILogger CreateLogger(string categoryName) => new RecordingLogger(Entries);
        public void Dispose() { }
    }

    private sealed record LogEntry(LogLevel Level, string Message, Exception? Exception);

    private sealed class RecordingLogger(List<LogEntry> entries) : ILogger
    {
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
        public bool IsEnabled(LogLevel logLevel) => true;
        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception,
            Func<TState, Exception?, string> formatter) => entries.Add(new(logLevel, formatter(state, exception), exception));
    }
}
