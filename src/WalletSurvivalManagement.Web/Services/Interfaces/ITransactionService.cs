using WalletSurvivalManagement.Web.Models;
using WalletSurvivalManagement.Web.Repositories.Interfaces;
using WalletSurvivalManagement.Web.Algorithms;

namespace WalletSurvivalManagement.Web.Services.Interfaces;

public interface ITransactionService
{
    Task<ServiceResult<PagedResult<Transaction>>> GetHistoryAsync(TransactionFilter filter, CancellationToken cancellationToken = default);
    Task<ServiceResult<Transaction>> GetByIdAsync(int transactionId, CancellationToken cancellationToken = default);
    Task<ServiceResult<IReadOnlyList<Transaction>>> GetRecentActivityAsync(int count = 10, CancellationToken cancellationToken = default);
    Task<ServiceResult<IReadOnlyList<Transaction>>> SortHistoryAsync(TransactionFilter filter, TransactionSortOrder sortOrder, CancellationToken cancellationToken = default);
    Task<ServiceResult<Transaction>> SearchByIdAsync(int transactionId, TransactionFilter filter, CancellationToken cancellationToken = default);
    Task<ServiceResult<IReadOnlyList<Transaction>>> SearchByCategoryAsync(string category, TransactionFilter filter, CancellationToken cancellationToken = default);
    Task<ServiceResult<IReadOnlyList<Transaction>>> SearchByKeywordAsync(string keyword, TransactionFilter filter, CancellationToken cancellationToken = default);
}
