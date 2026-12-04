namespace WalletSurvivalManagement.Web.Services.Interfaces;

public interface IDashboardService
{
    Task<ServiceResult<DashboardSnapshot>> GetDashboardAsync(
        DateTime periodStart,
        DateTime periodEnd,
        CancellationToken cancellationToken = default);
}
