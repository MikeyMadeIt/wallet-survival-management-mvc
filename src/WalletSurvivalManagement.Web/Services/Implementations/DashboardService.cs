using WalletSurvivalManagement.Web.Services.Interfaces;

namespace WalletSurvivalManagement.Web.Services.Implementations;

public sealed class DashboardService(
    IWalletService wallets,
    IIncomeService income,
    IExpenseService expenses,
    IBudgetService budgets,
    ISavingsService savings,
    ITransactionService transactions,
    IFinancialReportService reports,
    ILogger<DashboardService> logger) : IDashboardService
{
    public async Task<ServiceResult<DashboardSnapshot>> GetDashboardAsync(
        DateTime periodStart,
        DateTime periodEnd,
        CancellationToken cancellationToken = default)
    {
        var start = periodStart.Date;
        var end = periodEnd.Date;
        if (end < start) return ServiceResult<DashboardSnapshot>.Failure("The selected period is invalid.");

        try
        {
            var walletResult = await wallets.GetAllAsync(cancellationToken);
            if (!walletResult.IsSuccess) return Failure(walletResult.Message);
            var incomeResult = await income.GetTotalAsync(start, end, cancellationToken);
            if (!incomeResult.IsSuccess) return Failure(incomeResult.Message);
            var expenseResult = await expenses.GetTotalAsync(start, end, cancellationToken);
            if (!expenseResult.IsSuccess) return Failure(expenseResult.Message);
            var budgetResult = await budgets.GetAllAsync(cancellationToken);
            if (!budgetResult.IsSuccess) return Failure(budgetResult.Message);
            var savingsResult = await savings.GetGoalsAsync(cancellationToken);
            if (!savingsResult.IsSuccess) return Failure(savingsResult.Message);
            var recentResult = await transactions.GetRecentActivityAsync(8, cancellationToken);
            if (!recentResult.IsSuccess) return Failure(recentResult.Message);

            var allWallets = walletResult.Data ?? Array.Empty<Models.Wallet>();
            var allGoals = savingsResult.Data ?? Array.Empty<SavingsGoalProgress>();
            var today = DateTime.Today;
            var activeBudgets = (budgetResult.Data ?? Array.Empty<BudgetSummary>())
                .Where(summary => summary.Budget.StartDate.Date <= today && summary.Budget.EndDate.Date >= today)
                .ToArray();
            var saved = allGoals.Aggregate(0L, (total, goal) => checked(total + goal.ContributedInCents));
            var target = allGoals.Aggregate(0L, (total, goal) => checked(total + goal.SavingsGoal.TargetAmountInCents));

            SurvivalEstimate? survival = null;
            string? survivalMessage = null;
            if (allWallets.Count > 0)
            {
                var survivalResult = await reports.EstimateOverallSurvivalAsync(start, end, cancellationToken);
                if (survivalResult.IsSuccess && survivalResult.Data is { IsAvailable: true } estimate)
                {
                    survival = estimate;
                }
                else
                {
                    survivalMessage = survivalResult.Data?.Message ?? survivalResult.Message;
                }
            }

            var totalBalance = allWallets.Aggregate(0L,
                (total, wallet) => checked(total + wallet.BalanceInCents));
            var snapshot = new DashboardSnapshot(
                start,
                end,
                totalBalance,
                incomeResult.Data,
                expenseResult.Data,
                allWallets.Count,
                saved,
                target,
                target == 0 ? null : (decimal)saved * 100m / target,
                allWallets,
                activeBudgets,
                allGoals,
                recentResult.Data ?? Array.Empty<Models.Transaction>(),
                survival,
                survivalMessage);
            return ServiceResult<DashboardSnapshot>.Success(snapshot);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested) { throw; }
        catch (Exception ex)
        {
            logger.LogError(ex, "Could not assemble the dashboard for {StartDate} through {EndDate}.", start, end);
            return Failure("Dashboard information could not be loaded.");
        }
    }

    private static ServiceResult<DashboardSnapshot> Failure(string message) =>
        ServiceResult<DashboardSnapshot>.Failure(message);
}
