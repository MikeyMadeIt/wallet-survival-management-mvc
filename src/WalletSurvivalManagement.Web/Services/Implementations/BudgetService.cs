using Microsoft.EntityFrameworkCore;
using WalletSurvivalManagement.Web.Models;
using WalletSurvivalManagement.Web.Repositories.Interfaces;
using WalletSurvivalManagement.Web.Services.Interfaces;
using WalletSurvivalManagement.Web.Algorithms;

namespace WalletSurvivalManagement.Web.Services.Implementations;

public sealed class BudgetService(IBudgetRepository budgets, ITransactionRepository transactions,
    BudgetCalculationAlgorithm calculation, ILogger<BudgetService> logger) : IBudgetService
{
    public Task<ServiceResult<Budget>> CreateAsync(string name, string category, long amountLimitInCents,
        DateTime startDate, DateTime endDate, CancellationToken cancellationToken = default) => SafeAsync(async () =>
    {
        var validation = Validate(name, category, amountLimitInCents, startDate, endDate);
        if (validation.Count != 0) return ServiceResult<Budget>.Failure("Budget details are invalid.", validation.ToArray());
        var budget = new Budget { Name = name.Trim(), Category = category.Trim(), AmountLimitInCents = amountLimitInCents, StartDate = startDate, EndDate = endDate };
        await budgets.AddAsync(budget, cancellationToken);
        return ServiceResult<Budget>.Success(budget, "Budget created.");
    }, cancellationToken);

    public Task<ServiceResult<IReadOnlyList<BudgetSummary>>> GetAllAsync(CancellationToken cancellationToken = default) => SafeAsync(async () =>
    {
        var all = await budgets.GetAllAsync(cancellationToken);
        var results = new List<BudgetSummary>(all.Count);
        foreach (var budget in all) results.Add(await SummarizeAsync(budget, cancellationToken));
        return ServiceResult<IReadOnlyList<BudgetSummary>>.Success(results);
    }, cancellationToken);

    public Task<ServiceResult<BudgetSummary>> GetByIdAsync(int budgetId, CancellationToken cancellationToken = default) => SafeAsync(async () =>
    {
        var budget = await budgets.GetByIdAsync(budgetId, cancellationToken);
        return budget is null ? ServiceResult<BudgetSummary>.Failure("Budget was not found.") : ServiceResult<BudgetSummary>.Success(await SummarizeAsync(budget, cancellationToken));
    }, cancellationToken);

    public Task<ServiceResult<Budget>> UpdateAsync(int budgetId, string name, string category, long amountLimitInCents,
        DateTime startDate, DateTime endDate, CancellationToken cancellationToken = default) => SafeAsync(async () =>
    {
        var validation = Validate(name, category, amountLimitInCents, startDate, endDate);
        if (validation.Count != 0) return ServiceResult<Budget>.Failure("Budget details are invalid.", validation.ToArray());
        var budget = await budgets.GetByIdForUpdateAsync(budgetId, cancellationToken);
        if (budget is null) return ServiceResult<Budget>.Failure("Budget was not found.");
        budget.Name = name.Trim(); budget.Category = category.Trim(); budget.AmountLimitInCents = amountLimitInCents;
        budget.StartDate = startDate; budget.EndDate = endDate;
        await budgets.UpdateAsync(budget, cancellationToken);
        return ServiceResult<Budget>.Success(budget, "Budget updated.");
    }, cancellationToken);

    public Task<ServiceResult<bool>> DeleteAsync(int budgetId, CancellationToken cancellationToken = default) => SafeAsync(async () =>
    {
        var budget = await budgets.GetByIdForUpdateAsync(budgetId, cancellationToken);
        if (budget is null) return ServiceResult<bool>.Failure("Budget was not found.");
        await budgets.DeleteAsync(budget, cancellationToken);
        return ServiceResult<bool>.Success(true, "Budget deleted.");
    }, cancellationToken);

    private async Task<BudgetSummary> SummarizeAsync(Budget budget, CancellationToken ct)
    {
        var spent = await transactions.GetExpenseTotalAsync(budget.Category, budget.StartDate, budget.EndDate, ct);
        var result = calculation.Calculate(budget.AmountLimitInCents, spent);
        return new(budget, result.TotalSpendingInCents, result.RemainingBudgetInCents, result.UsagePercentage ?? 0m)
        {
            OverBudgetInCents = result.OverBudgetAmountInCents
        };
    }

    private static List<string> Validate(string name, string category, long limit, DateTime start, DateTime end)
    {
        var errors = new List<string>();
        if (string.IsNullOrWhiteSpace(name)) errors.Add("Name is required."); else if (name.Trim().Length > 100) errors.Add("Name must be 100 characters or fewer.");
        if (string.IsNullOrWhiteSpace(category)) errors.Add("Category is required."); else if (category.Trim().Length > 100) errors.Add("Category must be 100 characters or fewer.");
        if (limit <= 0) errors.Add("Amount limit must be greater than zero.");
        if (end < start) errors.Add("End date must be on or after start date.");
        return errors;
    }

    private async Task<ServiceResult<T>> SafeAsync<T>(Func<Task<ServiceResult<T>>> action, CancellationToken ct)
    {
        try { ct.ThrowIfCancellationRequested(); return await action(); }
        catch (OperationCanceledException) when (ct.IsCancellationRequested) { throw; }
        catch (DbUpdateException ex) { logger.LogError(ex, "Budget database operation failed."); return ServiceResult<T>.Failure("Budget could not be saved."); }
        catch (Exception ex) { logger.LogError(ex, "Budget operation failed."); return ServiceResult<T>.Failure("Budget operation could not be completed."); }
    }
}
