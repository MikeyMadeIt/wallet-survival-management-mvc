using WalletSurvivalManagement.Web.Models;

namespace WalletSurvivalManagement.Web.Services.Interfaces;

public interface ISavingsService
{
    Task<ServiceResult<SavingsGoalProgress>> CreateGoalAsync(string name, long targetAmountInCents,
        DateTime? targetDate = null, CancellationToken cancellationToken = default);
    Task<ServiceResult<IReadOnlyList<SavingsGoalProgress>>> GetGoalsAsync(CancellationToken cancellationToken = default);
    Task<ServiceResult<SavingsGoalProgress>> GetGoalAsync(int savingsGoalId, CancellationToken cancellationToken = default);
    Task<ServiceResult<SavingsGoalProgress>> UpdateGoalAsync(int savingsGoalId, string name, long targetAmountInCents,
        DateTime? targetDate = null, CancellationToken cancellationToken = default);
    Task<ServiceResult<bool>> DeleteGoalAsync(int savingsGoalId, CancellationToken cancellationToken = default);
    Task<ServiceResult<SavingsContribution>> RecordContributionAsync(int savingsGoalId, int walletId,
        long amountInCents, string? description = null, DateTime? contributionDate = null,
        CancellationToken cancellationToken = default);
    Task<ServiceResult<IReadOnlyList<SavingsContribution>>> GetContributionsAsync(int savingsGoalId,
        CancellationToken cancellationToken = default);
}
