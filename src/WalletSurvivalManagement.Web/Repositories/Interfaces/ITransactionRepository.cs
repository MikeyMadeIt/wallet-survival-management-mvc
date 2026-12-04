using WalletSurvivalManagement.Web.Models;

namespace WalletSurvivalManagement.Web.Repositories.Interfaces;

public interface ITransactionRepository
{
    Task<Transaction?> GetByIdAsync(int transactionId, CancellationToken cancellationToken = default);
    Task<(IReadOnlyList<Transaction> Items, int TotalCount)> GetPageAsync(
        TransactionFilter filter,
        CancellationToken cancellationToken = default);
    Task<long> GetExpenseTotalAsync(
        string category,
        DateTime startDate,
        DateTime endDate,
        CancellationToken cancellationToken = default);
    Task<long> GetExpenseTotalForWalletAsync(
        int walletId,
        DateTime startDate,
        DateTime endDate,
        CancellationToken cancellationToken = default);
    Task<IReadOnlyDictionary<int, long>> GetExpenseTotalsByWalletAsync(
        DateTime startDate,
        DateTime endDate,
        CancellationToken cancellationToken = default);
    Task<long> GetTransactionTotalAsync(
        TransactionType type,
        DateTime startDate,
        DateTime endDate,
        CancellationToken cancellationToken = default);
    Task<IReadOnlyList<Transaction>> GetExpensesAsync(
        int? walletId = null,
        DateTime? startDate = null,
        DateTime? endDate = null,
        CancellationToken cancellationToken = default);
    Task AddAsync(Transaction transaction, CancellationToken cancellationToken = default);
}
