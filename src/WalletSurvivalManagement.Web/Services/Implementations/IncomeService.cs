using WalletSurvivalManagement.Web.Data;
using WalletSurvivalManagement.Web.Models;
using WalletSurvivalManagement.Web.Repositories.Interfaces;
using WalletSurvivalManagement.Web.Services.Interfaces;

namespace WalletSurvivalManagement.Web.Services.Implementations;

public sealed class IncomeService : IIncomeService
{
    private readonly FinancialTransactionService _service;
    private readonly ITransactionRepository _transactions;
    private readonly ILogger<IncomeService> _logger;

    public IncomeService(ApplicationDbContext db, IWalletRepository wallets, ITransactionRepository transactions, ILogger<IncomeService> logger)
    {
        _service = new FinancialTransactionService(db, wallets, transactions, logger);
        _transactions = transactions;
        _logger = logger;
    }

    public Task<ServiceResult<Transaction>> RecordAsync(int walletId, long amountInCents, string category,
        string? description = null, DateTime? transactionDate = null, CancellationToken cancellationToken = default) =>
        _service.RecordAsync(TransactionType.Income, walletId, amountInCents, category, description, transactionDate, cancellationToken);

    public async Task<ServiceResult<long>> GetTotalAsync(DateTime startDate, DateTime endDate, CancellationToken cancellationToken = default)
    {
        if (endDate.Date < startDate.Date) return ServiceResult<long>.Failure("Date range is invalid.");
        try
        {
            return ServiceResult<long>.Success(await _transactions.GetTransactionTotalAsync(
                TransactionType.Income, startDate, endDate, cancellationToken));
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested) { throw; }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Could not calculate income total.");
            return ServiceResult<long>.Failure("Income total could not be calculated.");
        }
    }
}
