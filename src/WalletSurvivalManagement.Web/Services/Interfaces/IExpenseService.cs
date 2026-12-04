using WalletSurvivalManagement.Web.Models;

namespace WalletSurvivalManagement.Web.Services.Interfaces;

public interface IExpenseService
{
    Task<ServiceResult<Transaction>> RecordAsync(int walletId, long amountInCents, string category,
        string? description = null, DateTime? transactionDate = null, CancellationToken cancellationToken = default);
    Task<ServiceResult<long>> GetTotalAsync(DateTime startDate, DateTime endDate, CancellationToken cancellationToken = default);
    Task<ServiceResult<IReadOnlyDictionary<string, long>>> GetCategoryTotalsAsync(
        DateTime? startDate = null, DateTime? endDate = null, CancellationToken cancellationToken = default);
    Task<ServiceResult<IReadOnlyDictionary<int, long>>> GetWalletTotalsAsync(
        DateTime startDate, DateTime endDate, CancellationToken cancellationToken = default);
}
