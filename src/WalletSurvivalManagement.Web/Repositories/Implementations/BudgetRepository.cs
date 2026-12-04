using Microsoft.EntityFrameworkCore;
using WalletSurvivalManagement.Web.Data;
using WalletSurvivalManagement.Web.Models;
using WalletSurvivalManagement.Web.Repositories.Interfaces;

namespace WalletSurvivalManagement.Web.Repositories.Implementations;

public sealed class BudgetRepository(ApplicationDbContext dbContext) : IBudgetRepository
{
    public async Task<IReadOnlyList<Budget>> GetAllAsync(CancellationToken cancellationToken = default) =>
        await dbContext.Budgets.AsNoTracking()
            .OrderBy(budget => budget.StartDate)
            .ThenBy(budget => budget.Name)
            .ToListAsync(cancellationToken);

    public Task<Budget?> GetByIdAsync(int budgetId, CancellationToken cancellationToken = default) =>
        dbContext.Budgets.AsNoTracking().SingleOrDefaultAsync(
            budget => budget.BudgetId == budgetId, cancellationToken);

    public Task<Budget?> GetByIdForUpdateAsync(int budgetId, CancellationToken cancellationToken = default) =>
        dbContext.Budgets.SingleOrDefaultAsync(budget => budget.BudgetId == budgetId, cancellationToken);

    public async Task AddAsync(Budget budget, CancellationToken cancellationToken = default)
    {
        dbContext.Budgets.Add(budget);
        await dbContext.SaveChangesAsync(cancellationToken);
    }

    public async Task UpdateAsync(Budget budget, CancellationToken cancellationToken = default)
    {
        dbContext.Entry(budget).State = EntityState.Modified;
        await dbContext.SaveChangesAsync(cancellationToken);
    }

    public async Task DeleteAsync(Budget budget, CancellationToken cancellationToken = default)
    {
        dbContext.Budgets.Remove(budget);
        await dbContext.SaveChangesAsync(cancellationToken);
    }
}
