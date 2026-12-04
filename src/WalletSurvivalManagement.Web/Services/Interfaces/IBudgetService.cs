using WalletSurvivalManagement.Web.Models;

namespace WalletSurvivalManagement.Web.Services.Interfaces;

public interface IBudgetService
{
    Task<ServiceResult<Budget>> CreateAsync(string name, string category, long amountLimitInCents,
        DateTime startDate, DateTime endDate, CancellationToken cancellationToken = default);
    Task<ServiceResult<IReadOnlyList<BudgetSummary>>> GetAllAsync(CancellationToken cancellationToken = default);
    Task<ServiceResult<BudgetSummary>> GetByIdAsync(int budgetId, CancellationToken cancellationToken = default);
    Task<ServiceResult<Budget>> UpdateAsync(int budgetId, string name, string category, long amountLimitInCents,
        DateTime startDate, DateTime endDate, CancellationToken cancellationToken = default);
    Task<ServiceResult<bool>> DeleteAsync(int budgetId, CancellationToken cancellationToken = default);
}
