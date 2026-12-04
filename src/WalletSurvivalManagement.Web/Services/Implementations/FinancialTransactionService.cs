using Microsoft.EntityFrameworkCore;
using WalletSurvivalManagement.Web.Data;
using WalletSurvivalManagement.Web.Models;
using WalletSurvivalManagement.Web.Repositories.Interfaces;

namespace WalletSurvivalManagement.Web.Services.Implementations;

internal sealed class FinancialTransactionService(
    ApplicationDbContext dbContext,
    IWalletRepository wallets,
    ITransactionRepository transactions,
    ILogger logger)
{
    public async Task<ServiceResult<Transaction>> RecordAsync(TransactionType type, int walletId, long amountInCents,
        string category, string? description, DateTime? transactionDate, CancellationToken cancellationToken)
    {
        if (walletId <= 0) return ServiceResult<Transaction>.Failure("A valid wallet is required.", "Wallet ID must be positive.");
        if (amountInCents <= 0) return ServiceResult<Transaction>.Failure("Amount must be greater than zero.", "Amount must be positive.");
        category = category?.Trim() ?? string.Empty;
        if (category.Length == 0) return ServiceResult<Transaction>.Failure("Category is required.", "Category is required.");
        if (category.Length > 100) return ServiceResult<Transaction>.Failure("Category is too long.", "Category must be 100 characters or fewer.");
        description = string.IsNullOrWhiteSpace(description) ? null : description.Trim();
        if (description?.Length > 500) return ServiceResult<Transaction>.Failure("Description is too long.", "Description must be 500 characters or fewer.");

        try
        {
            await using var dbTransaction = await dbContext.Database.BeginTransactionAsync(cancellationToken);
            try
            {
                var wallet = await wallets.GetByIdForUpdateAsync(walletId, cancellationToken);
                if (wallet is null) return await RollbackFailureAsync(dbTransaction, "Wallet was not found.");
                if (type == TransactionType.Expense && wallet.BalanceInCents < amountInCents)
                    return await RollbackFailureAsync(dbTransaction, "Wallet balance is insufficient.", "Amount exceeds available wallet balance.");
                if (type == TransactionType.Income && wallet.BalanceInCents > long.MaxValue - amountInCents)
                    return await RollbackFailureAsync(dbTransaction, "Wallet balance would exceed the supported range.");

                var transaction = new Transaction
                {
                    WalletId = walletId,
                    Type = type,
                    AmountInCents = amountInCents,
                    Category = category,
                    Description = description,
                    TransactionDate = transactionDate ?? DateTime.UtcNow,
                    CreatedAt = DateTime.UtcNow
                };
                wallet.BalanceInCents = type == TransactionType.Income
                    ? wallet.BalanceInCents + amountInCents
                    : wallet.BalanceInCents - amountInCents;
                wallet.UpdatedAt = DateTime.UtcNow;
                await transactions.AddAsync(transaction, cancellationToken);
                await wallets.UpdateAsync(wallet, cancellationToken);
                await dbTransaction.CommitAsync(cancellationToken);
                return ServiceResult<Transaction>.Success(transaction, type == TransactionType.Income ? "Income recorded." : "Expense recorded.");
            }
            catch
            {
                await dbTransaction.RollbackAsync(CancellationToken.None);
                dbContext.ChangeTracker.Clear();
                throw;
            }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested) { throw; }
        catch (DbUpdateException ex)
        {
            dbContext.ChangeTracker.Clear();
            logger.LogError(ex, "Could not record {TransactionType}.", type);
            return ServiceResult<Transaction>.Failure("The financial record could not be saved.");
        }
        catch (Exception ex)
        {
            dbContext.ChangeTracker.Clear();
            logger.LogError(ex, "Could not record {TransactionType}.", type);
            return ServiceResult<Transaction>.Failure("The financial operation could not be completed.");
        }
    }

    private static async Task<ServiceResult<Transaction>> RollbackFailureAsync(
        Microsoft.EntityFrameworkCore.Storage.IDbContextTransaction transaction, string message, params string[] errors)
    {
        await transaction.RollbackAsync(CancellationToken.None);
        return ServiceResult<Transaction>.Failure(message, errors);
    }
}
