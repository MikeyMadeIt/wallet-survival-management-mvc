using WalletSurvivalManagement.Web.Algorithms;
using WalletSurvivalManagement.Web.Models;
using WalletSurvivalManagement.Web.Repositories.Interfaces;
using WalletSurvivalManagement.Web.Services.Interfaces;

namespace WalletSurvivalManagement.Web.Services.Implementations;

public sealed class FinancialReportService(
    IWalletRepository wallets,
    ITransactionRepository transactions,
    SurvivalCalculationAlgorithm survivalCalculation,
    ILogger<FinancialReportService> logger) : IFinancialReportService
{
    public async Task<ServiceResult<SurvivalEstimate>> EstimateOverallSurvivalAsync(
        DateTime observationStart,
        DateTime observationEnd,
        CancellationToken cancellationToken = default)
    {
        var start = observationStart.Date;
        var end = observationEnd.Date;
        if (end < start) return ServiceResult<SurvivalEstimate>.Failure("Observation end date must be on or after its start date.");

        try
        {
            var allWallets = await wallets.GetAllAsync(cancellationToken);
            var availableBalance = allWallets.Aggregate(0L,
                (total, wallet) => checked(total + wallet.BalanceInCents));
            var totalExpenses = await transactions.GetTransactionTotalAsync(
                TransactionType.Expense, start, end, cancellationToken);
            var observedDays = checked((end - start).Days + 1);
            var result = survivalCalculation.Calculate(availableBalance, totalExpenses, observedDays);
            return ServiceResult<SurvivalEstimate>.Success(
                new(result.IsAvailable, result.AverageDailyExpenseInCents, result.EstimatedSurvivalDays,
                    result.Message, result.ObservationDays),
                result.IsAvailable ? "Survival estimate calculated." : result.Message);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested) { throw; }
        catch (Exception ex)
        {
            logger.LogError(ex, "Could not calculate an overall survival estimate.");
            return ServiceResult<SurvivalEstimate>.Failure("Survival estimate could not be calculated.");
        }
    }

    public async Task<ServiceResult<SurvivalEstimate>> EstimateSurvivalAsync(
        int walletId,
        DateTime observationStart,
        DateTime observationEnd,
        CancellationToken cancellationToken = default)
    {
        if (walletId <= 0) return ServiceResult<SurvivalEstimate>.Failure("Wallet ID must be positive.");
        var start = observationStart.Date;
        var end = observationEnd.Date;
        if (end < start) return ServiceResult<SurvivalEstimate>.Failure("Observation end date must be on or after its start date.");

        try
        {
            var wallet = await wallets.GetByIdAsync(walletId, cancellationToken);
            if (wallet is null) return ServiceResult<SurvivalEstimate>.Failure("Wallet was not found.");
            var observedDays = checked((end - start).Days + 1);
            var totalExpenses = await transactions.GetExpenseTotalForWalletAsync(walletId, start, end, cancellationToken);
            var result = survivalCalculation.Calculate(wallet.BalanceInCents, totalExpenses, observedDays);
            var estimate = new SurvivalEstimate(result.IsAvailable, result.AverageDailyExpenseInCents,
                result.EstimatedSurvivalDays, result.Message, result.ObservationDays);
            return ServiceResult<SurvivalEstimate>.Success(estimate, result.IsAvailable ? "Survival estimate calculated." : result.Message);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested) { throw; }
        catch (Exception ex)
        {
            logger.LogError(ex, "Could not calculate a survival estimate for wallet {WalletId}.", walletId);
            return ServiceResult<SurvivalEstimate>.Failure("Survival estimate could not be calculated.");
        }
    }
}
