using Microsoft.EntityFrameworkCore;
using WalletSurvivalManagement.Web.Data;
using WalletSurvivalManagement.Web.Models;
using WalletSurvivalManagement.Web.Repositories.Interfaces;

namespace WalletSurvivalManagement.Web.Repositories.Implementations;

public sealed class SavingsContributionRepository(ApplicationDbContext dbContext)
    : ISavingsContributionRepository
{
    public async Task<IReadOnlyList<SavingsContribution>> GetForGoalAsync(
        int savingsGoalId,
        CancellationToken cancellationToken = default) =>
        await dbContext.SavingsContributions.AsNoTracking()
            .Where(contribution => contribution.SavingsGoalId == savingsGoalId)
            .OrderByDescending(contribution => contribution.ContributionDate)
            .ThenByDescending(contribution => contribution.ContributionId)
            .ToListAsync(cancellationToken);

    public async Task<long> GetTotalForGoalAsync(
        int savingsGoalId,
        CancellationToken cancellationToken = default) =>
        await dbContext.SavingsContributions.AsNoTracking()
            .Where(contribution => contribution.SavingsGoalId == savingsGoalId)
            .SumAsync(contribution => (long?)contribution.AmountInCents, cancellationToken) ?? 0L;

    public async Task<IReadOnlyDictionary<int, long>> GetTotalsForGoalsAsync(
        IReadOnlyCollection<int> savingsGoalIds,
        CancellationToken cancellationToken = default)
    {
        if (savingsGoalIds.Count == 0)
        {
            return new Dictionary<int, long>();
        }

        var totals = await dbContext.SavingsContributions.AsNoTracking()
            .Where(contribution => savingsGoalIds.Contains(contribution.SavingsGoalId))
            .GroupBy(contribution => contribution.SavingsGoalId)
            .Select(group => new { SavingsGoalId = group.Key, Total = group.Sum(item => item.AmountInCents) })
            .ToListAsync(cancellationToken);

        return totals.ToDictionary(item => item.SavingsGoalId, item => item.Total);
    }

    public Task<bool> HasContributionsForGoalAsync(
        int savingsGoalId,
        CancellationToken cancellationToken = default) =>
        dbContext.SavingsContributions.AsNoTracking()
            .AnyAsync(contribution => contribution.SavingsGoalId == savingsGoalId, cancellationToken);

    public async Task AddAsync(
        SavingsContribution contribution,
        CancellationToken cancellationToken = default)
    {
        dbContext.SavingsContributions.Add(contribution);
        await dbContext.SaveChangesAsync(cancellationToken);
    }
}
