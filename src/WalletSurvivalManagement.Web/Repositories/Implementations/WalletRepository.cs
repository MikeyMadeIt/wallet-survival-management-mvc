using Microsoft.EntityFrameworkCore;
using WalletSurvivalManagement.Web.Data;
using WalletSurvivalManagement.Web.Models;
using WalletSurvivalManagement.Web.Repositories.Interfaces;

namespace WalletSurvivalManagement.Web.Repositories.Implementations;

public sealed class WalletRepository(ApplicationDbContext dbContext) : IWalletRepository
{
    public async Task<IReadOnlyList<Wallet>> GetAllAsync(CancellationToken cancellationToken = default) =>
        await dbContext.Wallets.AsNoTracking()
            .OrderBy(wallet => wallet.Name)
            .ToListAsync(cancellationToken);

    public Task<Wallet?> GetByIdAsync(int walletId, CancellationToken cancellationToken = default) =>
        dbContext.Wallets.AsNoTracking().SingleOrDefaultAsync(
            wallet => wallet.WalletId == walletId, cancellationToken);

    public Task<Wallet?> GetByIdForUpdateAsync(int walletId, CancellationToken cancellationToken = default) =>
        dbContext.Wallets.SingleOrDefaultAsync(wallet => wallet.WalletId == walletId, cancellationToken);

    public Task<bool> NameExistsAsync(
        string name,
        int? excludingWalletId = null,
        CancellationToken cancellationToken = default)
    {
        var normalizedName = name.Trim();
        var query = dbContext.Wallets.AsNoTracking().Where(wallet =>
            EF.Functions.Collate(wallet.Name, "NOCASE") == normalizedName);

        if (excludingWalletId.HasValue)
        {
            query = query.Where(wallet => wallet.WalletId != excludingWalletId.Value);
        }

        return query.AnyAsync(cancellationToken);
    }

    public async Task<bool> HasFinancialHistoryAsync(int walletId, CancellationToken cancellationToken = default)
    {
        if (await dbContext.Transactions.AsNoTracking().AnyAsync(
                transaction => transaction.WalletId == walletId, cancellationToken))
        {
            return true;
        }

        return await dbContext.SavingsContributions.AsNoTracking().AnyAsync(
            contribution => contribution.WalletId == walletId, cancellationToken);
    }

    public async Task AddAsync(Wallet wallet, CancellationToken cancellationToken = default)
    {
        dbContext.Wallets.Add(wallet);
        await dbContext.SaveChangesAsync(cancellationToken);
    }

    public async Task UpdateAsync(Wallet wallet, CancellationToken cancellationToken = default)
    {
        dbContext.Entry(wallet).State = EntityState.Modified;
        await dbContext.SaveChangesAsync(cancellationToken);
    }

    public async Task DeleteAsync(Wallet wallet, CancellationToken cancellationToken = default)
    {
        dbContext.Wallets.Remove(wallet);
        await dbContext.SaveChangesAsync(cancellationToken);
    }
}
