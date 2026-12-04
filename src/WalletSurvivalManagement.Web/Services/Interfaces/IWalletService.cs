using WalletSurvivalManagement.Web.Models;

namespace WalletSurvivalManagement.Web.Services.Interfaces;

public interface IWalletService
{
    Task<ServiceResult<Wallet>> CreateAsync(string name, CancellationToken cancellationToken = default);
    Task<ServiceResult<IReadOnlyList<Wallet>>> GetAllAsync(CancellationToken cancellationToken = default);
    Task<ServiceResult<Wallet>> GetByIdAsync(int walletId, CancellationToken cancellationToken = default);
    Task<ServiceResult<Wallet>> UpdateNameAsync(int walletId, string name, CancellationToken cancellationToken = default);
    Task<ServiceResult<bool>> DeleteAsync(int walletId, CancellationToken cancellationToken = default);
}
