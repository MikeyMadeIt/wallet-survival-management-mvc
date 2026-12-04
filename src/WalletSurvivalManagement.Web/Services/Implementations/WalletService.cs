using Microsoft.EntityFrameworkCore;
using WalletSurvivalManagement.Web.Models;
using WalletSurvivalManagement.Web.Repositories.Interfaces;
using WalletSurvivalManagement.Web.Services.Interfaces;

namespace WalletSurvivalManagement.Web.Services.Implementations;

public sealed class WalletService(IWalletRepository wallets, ILogger<WalletService> logger) : IWalletService
{
    public Task<ServiceResult<Wallet>> CreateAsync(string name, CancellationToken cancellationToken = default) => RunAsync(nameof(CreateAsync), async () =>
    {
        var normalized = Normalize(name);
        if (normalized.Length == 0) return ServiceResult<Wallet>.Failure("Wallet name is required.", "Name is required.");
        if (normalized.Length > 100) return ServiceResult<Wallet>.Failure("Wallet name is too long.", "Name must be 100 characters or fewer.");
        if (await wallets.NameExistsAsync(normalized, cancellationToken: cancellationToken))
            return ServiceResult<Wallet>.Failure("A wallet with that name already exists.", "Wallet names must be unique.");

        var wallet = new Wallet { Name = normalized };
        await wallets.AddAsync(wallet, cancellationToken);
        return ServiceResult<Wallet>.Success(wallet, "Wallet created.");
    }, cancellationToken);

    public Task<ServiceResult<IReadOnlyList<Wallet>>> GetAllAsync(CancellationToken cancellationToken = default) => RunAsync(nameof(GetAllAsync), async () =>
        ServiceResult<IReadOnlyList<Wallet>>.Success(await wallets.GetAllAsync(cancellationToken)), cancellationToken);

    public Task<ServiceResult<Wallet>> GetByIdAsync(int walletId, CancellationToken cancellationToken = default) => RunAsync(nameof(GetByIdAsync), async () =>
    {
        if (walletId <= 0) return ServiceResult<Wallet>.Failure("Wallet ID must be positive.");
        var wallet = await wallets.GetByIdAsync(walletId, cancellationToken);
        return wallet is null ? ServiceResult<Wallet>.Failure("Wallet was not found.") : ServiceResult<Wallet>.Success(wallet);
    }, cancellationToken);

    public Task<ServiceResult<Wallet>> UpdateNameAsync(int walletId, string name, CancellationToken cancellationToken = default) => RunAsync(nameof(UpdateNameAsync), async () =>
    {
        var normalized = Normalize(name);
        if (normalized.Length == 0) return ServiceResult<Wallet>.Failure("Wallet name is required.", "Name is required.");
        if (normalized.Length > 100) return ServiceResult<Wallet>.Failure("Wallet name is too long.", "Name must be 100 characters or fewer.");
        var wallet = await wallets.GetByIdForUpdateAsync(walletId, cancellationToken);
        if (wallet is null) return ServiceResult<Wallet>.Failure("Wallet was not found.");
        if (await wallets.NameExistsAsync(normalized, walletId, cancellationToken))
            return ServiceResult<Wallet>.Failure("A wallet with that name already exists.", "Wallet names must be unique.");
        wallet.Name = normalized;
        wallet.UpdatedAt = DateTime.UtcNow;
        await wallets.UpdateAsync(wallet, cancellationToken);
        return ServiceResult<Wallet>.Success(wallet, "Wallet name updated.");
    }, cancellationToken);

    public Task<ServiceResult<bool>> DeleteAsync(int walletId, CancellationToken cancellationToken = default) => RunAsync(nameof(DeleteAsync), async () =>
    {
        var wallet = await wallets.GetByIdForUpdateAsync(walletId, cancellationToken);
        if (wallet is null) return ServiceResult<bool>.Failure("Wallet was not found.");
        if (await wallets.HasFinancialHistoryAsync(walletId, cancellationToken))
            return ServiceResult<bool>.Failure("Wallet cannot be deleted because it has financial history.");
        await wallets.DeleteAsync(wallet, cancellationToken);
        return ServiceResult<bool>.Success(true, "Wallet deleted.");
    }, cancellationToken);

    private async Task<ServiceResult<T>> RunAsync<T>(string operationName,
        Func<Task<ServiceResult<T>>> operation, CancellationToken ct)
    {
        try { ct.ThrowIfCancellationRequested(); return await operation(); }
        catch (OperationCanceledException) when (ct.IsCancellationRequested) { throw; }
        catch (DbUpdateException ex)
        {
            logger.LogError(ex, "Wallet database operation {Operation} failed.", operationName);
            return ServiceResult<T>.Failure("The wallet could not be saved.");
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Wallet operation {Operation} failed.", operationName);
            return ServiceResult<T>.Failure("The wallet operation could not be completed.");
        }
    }

    private static string Normalize(string? name) => name?.Trim() ?? string.Empty;
}
