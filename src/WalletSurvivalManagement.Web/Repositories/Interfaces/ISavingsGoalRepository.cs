using WalletSurvivalManagement.Web.Models;

namespace WalletSurvivalManagement.Web.Repositories.Interfaces;

public interface ISavingsGoalRepository
{
    Task<IReadOnlyList<SavingsGoal>> GetAllAsync(CancellationToken cancellationToken = default);
    Task<SavingsGoal?> GetByIdAsync(int savingsGoalId, CancellationToken cancellationToken = default);
    Task<SavingsGoal?> GetByIdForUpdateAsync(int savingsGoalId, CancellationToken cancellationToken = default);
    Task AddAsync(SavingsGoal savingsGoal, CancellationToken cancellationToken = default);
    Task UpdateAsync(SavingsGoal savingsGoal, CancellationToken cancellationToken = default);
    Task DeleteAsync(SavingsGoal savingsGoal, CancellationToken cancellationToken = default);
}
