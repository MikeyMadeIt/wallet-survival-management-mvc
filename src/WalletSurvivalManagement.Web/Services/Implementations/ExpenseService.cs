using WalletSurvivalManagement.Web.Data;
using WalletSurvivalManagement.Web.Models;
using WalletSurvivalManagement.Web.Repositories.Interfaces;
using WalletSurvivalManagement.Web.Services.Interfaces;
using WalletSurvivalManagement.Web.Algorithms;
using Microsoft.EntityFrameworkCore;

namespace WalletSurvivalManagement.Web.Services.Implementations;

public sealed class ExpenseService : IExpenseService
{
    private readonly FinancialTransactionService _service;
    private readonly ITransactionRepository _transactions;
    private readonly ExpenseGroupingAlgorithm _grouping;
    private readonly ILogger<ExpenseService> _logger;

    public ExpenseService(ApplicationDbContext db, IWalletRepository wallets, ITransactionRepository transactions,
        ExpenseGroupingAlgorithm grouping, ILogger<ExpenseService> logger)
    {
        _service = new FinancialTransactionService(db, wallets, transactions, logger);
        _transactions = transactions;
        _grouping = grouping;
        _logger = logger;
    }

    public Task<ServiceResult<Transaction>> RecordAsync(int walletId, long amountInCents, string category,
        string? description = null, DateTime? transactionDate = null, CancellationToken cancellationToken = default) =>
        _service.RecordAsync(TransactionType.Expense, walletId, amountInCents, category, description, transactionDate, cancellationToken);

    public async Task<ServiceResult<long>> GetTotalAsync(DateTime startDate, DateTime endDate, CancellationToken cancellationToken = default)
    {
        if (endDate.Date < startDate.Date) return ServiceResult<long>.Failure("Date range is invalid.");
        try
        {
            return ServiceResult<long>.Success(await _transactions.GetTransactionTotalAsync(
                TransactionType.Expense, startDate, endDate, cancellationToken));
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested) { throw; }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Could not calculate expense total.");
            return ServiceResult<long>.Failure("Expense total could not be calculated.");
        }
    }

    public async Task<ServiceResult<IReadOnlyDictionary<string, long>>> GetCategoryTotalsAsync(
        DateTime? startDate = null, DateTime? endDate = null, CancellationToken cancellationToken = default)
    {
        if (startDate.HasValue && endDate.HasValue && startDate.Value.Date > endDate.Value.Date)
            return ServiceResult<IReadOnlyDictionary<string, long>>.Failure("Date range is invalid.", "Start date must not be after end date.");
        try
        {
            var expenses = await _transactions.GetExpensesAsync(startDate: startDate, endDate: endDate, cancellationToken: cancellationToken);
            return ServiceResult<IReadOnlyDictionary<string, long>>.Success(_grouping.GroupByCategory(expenses));
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested) { throw; }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Could not calculate expense totals by category.");
            return ServiceResult<IReadOnlyDictionary<string, long>>.Failure("Expense totals could not be calculated.");
        }
    }

    public async Task<ServiceResult<IReadOnlyDictionary<int, long>>> GetWalletTotalsAsync(
        DateTime startDate, DateTime endDate, CancellationToken cancellationToken = default)
    {
        if (endDate.Date < startDate.Date) return ServiceResult<IReadOnlyDictionary<int, long>>.Failure("Date range is invalid.");
        try
        {
            return ServiceResult<IReadOnlyDictionary<int, long>>.Success(
                await _transactions.GetExpenseTotalsByWalletAsync(startDate, endDate, cancellationToken));
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested) { throw; }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Could not calculate expense totals by wallet.");
            return ServiceResult<IReadOnlyDictionary<int, long>>.Failure("Expense totals by wallet could not be calculated.");
        }
    }
}
