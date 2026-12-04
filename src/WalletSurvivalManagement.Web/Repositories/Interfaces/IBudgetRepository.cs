using WalletSurvivalManagement.Web.Models;

namespace WalletSurvivalManagement.Web.Repositories.Interfaces;

public interface IBudgetRepository
{
    Task<IReadOnlyList<Budget>> GetAllAsync(CancellationToken cancellationToken = default);
    Task<Budget?> GetByIdAsync(int budgetId, CancellationToken cancellationToken = default);
    Task<Budget?> GetByIdForUpdateAsync(int budgetId, CancellationToken cancellationToken = default);
    Task AddAsync(Budget budget, CancellationToken cancellationToken = default);
    Task UpdateAsync(Budget budget, CancellationToken cancellationToken = default);
    Task DeleteAsync(Budget budget, CancellationToken cancellationToken = default);
}
