using WalletSurvivalManagement.Web.Models;

namespace WalletSurvivalManagement.Web.Repositories.Interfaces;

public interface ISavingsContributionRepository
{
    Task<IReadOnlyList<SavingsContribution>> GetForGoalAsync(
        int savingsGoalId,
        CancellationToken cancellationToken = default);
    Task<long> GetTotalForGoalAsync(int savingsGoalId, CancellationToken cancellationToken = default);
    Task<IReadOnlyDictionary<int, long>> GetTotalsForGoalsAsync(
        IReadOnlyCollection<int> savingsGoalIds,
        CancellationToken cancellationToken = default);
    Task<bool> HasContributionsForGoalAsync(int savingsGoalId, CancellationToken cancellationToken = default);
    Task AddAsync(SavingsContribution contribution, CancellationToken cancellationToken = default);
}
