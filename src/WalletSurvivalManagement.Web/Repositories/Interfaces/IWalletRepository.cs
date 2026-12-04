using WalletSurvivalManagement.Web.Models;

namespace WalletSurvivalManagement.Web.Repositories.Interfaces;

public interface IWalletRepository
{
    Task<IReadOnlyList<Wallet>> GetAllAsync(CancellationToken cancellationToken = default);
    Task<Wallet?> GetByIdAsync(int walletId, CancellationToken cancellationToken = default);
    Task<Wallet?> GetByIdForUpdateAsync(int walletId, CancellationToken cancellationToken = default);
    Task<bool> NameExistsAsync(string name, int? excludingWalletId = null, CancellationToken cancellationToken = default);
    Task<bool> HasFinancialHistoryAsync(int walletId, CancellationToken cancellationToken = default);
    Task AddAsync(Wallet wallet, CancellationToken cancellationToken = default);
    Task UpdateAsync(Wallet wallet, CancellationToken cancellationToken = default);
    Task DeleteAsync(Wallet wallet, CancellationToken cancellationToken = default);
}
