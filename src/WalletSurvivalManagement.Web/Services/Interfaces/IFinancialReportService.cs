namespace WalletSurvivalManagement.Web.Services.Interfaces;

public interface IFinancialReportService
{
    Task<ServiceResult<SurvivalEstimate>> EstimateSurvivalAsync(
        int walletId,
        DateTime observationStart,
        DateTime observationEnd,
        CancellationToken cancellationToken = default);
    Task<ServiceResult<SurvivalEstimate>> EstimateOverallSurvivalAsync(
        DateTime observationStart,
        DateTime observationEnd,
        CancellationToken cancellationToken = default);
}
