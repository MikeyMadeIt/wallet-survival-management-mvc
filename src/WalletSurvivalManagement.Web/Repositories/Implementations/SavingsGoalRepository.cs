using Microsoft.EntityFrameworkCore;
using WalletSurvivalManagement.Web.Data;
using WalletSurvivalManagement.Web.Models;
using WalletSurvivalManagement.Web.Repositories.Interfaces;

namespace WalletSurvivalManagement.Web.Repositories.Implementations;

public sealed class SavingsGoalRepository(ApplicationDbContext dbContext) : ISavingsGoalRepository
{
    public async Task<IReadOnlyList<SavingsGoal>> GetAllAsync(CancellationToken cancellationToken = default) =>
        await dbContext.SavingsGoals.AsNoTracking()
            .OrderBy(goal => goal.Name)
            .ToListAsync(cancellationToken);

    public Task<SavingsGoal?> GetByIdAsync(int savingsGoalId, CancellationToken cancellationToken = default) =>
        dbContext.SavingsGoals.AsNoTracking().SingleOrDefaultAsync(
            goal => goal.SavingsGoalId == savingsGoalId, cancellationToken);

    public Task<SavingsGoal?> GetByIdForUpdateAsync(int savingsGoalId, CancellationToken cancellationToken = default) =>
        dbContext.SavingsGoals.SingleOrDefaultAsync(
            goal => goal.SavingsGoalId == savingsGoalId, cancellationToken);

    public async Task AddAsync(SavingsGoal savingsGoal, CancellationToken cancellationToken = default)
    {
        dbContext.SavingsGoals.Add(savingsGoal);
        await dbContext.SaveChangesAsync(cancellationToken);
    }

    public async Task UpdateAsync(SavingsGoal savingsGoal, CancellationToken cancellationToken = default)
    {
        dbContext.Entry(savingsGoal).State = EntityState.Modified;
        await dbContext.SaveChangesAsync(cancellationToken);
    }

    public async Task DeleteAsync(SavingsGoal savingsGoal, CancellationToken cancellationToken = default)
    {
        dbContext.SavingsGoals.Remove(savingsGoal);
        await dbContext.SaveChangesAsync(cancellationToken);
    }
}
