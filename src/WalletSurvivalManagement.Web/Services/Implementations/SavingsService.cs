using Microsoft.EntityFrameworkCore;
using WalletSurvivalManagement.Web.Data;
using WalletSurvivalManagement.Web.Models;
using WalletSurvivalManagement.Web.Repositories.Interfaces;
using WalletSurvivalManagement.Web.Services.Interfaces;

namespace WalletSurvivalManagement.Web.Services.Implementations;

public sealed class SavingsService(
    ApplicationDbContext dbContext,
    IWalletRepository wallets,
    ISavingsGoalRepository goals,
    ISavingsContributionRepository contributions,
    ILogger<SavingsService> logger) : ISavingsService
{
    public Task<ServiceResult<SavingsGoalProgress>> CreateGoalAsync(string name, long targetAmountInCents,
        DateTime? targetDate = null, CancellationToken cancellationToken = default) => SafeAsync(async () =>
    {
        var error = ValidateGoal(name, targetAmountInCents);
        if (error is not null) return ServiceResult<SavingsGoalProgress>.Failure("Savings goal details are invalid.", error);
        var goal = new SavingsGoal { Name = name.Trim(), TargetAmountInCents = targetAmountInCents, TargetDate = targetDate };
        await goals.AddAsync(goal, cancellationToken);
        return ServiceResult<SavingsGoalProgress>.Success(ToProgress(goal, 0), "Savings goal created.");
    }, cancellationToken);

    public Task<ServiceResult<IReadOnlyList<SavingsGoalProgress>>> GetGoalsAsync(CancellationToken cancellationToken = default) => SafeAsync(async () =>
    {
        var all = await goals.GetAllAsync(cancellationToken);
        var totals = await contributions.GetTotalsForGoalsAsync(all.Select(g => g.SavingsGoalId).ToArray(), cancellationToken);
        return ServiceResult<IReadOnlyList<SavingsGoalProgress>>.Success(all.Select(g => ToProgress(g, totals.GetValueOrDefault(g.SavingsGoalId))).ToArray());
    }, cancellationToken);

    public Task<ServiceResult<SavingsGoalProgress>> GetGoalAsync(int savingsGoalId, CancellationToken cancellationToken = default) => SafeAsync(async () =>
    {
        var goal = await goals.GetByIdAsync(savingsGoalId, cancellationToken);
        if (goal is null) return ServiceResult<SavingsGoalProgress>.Failure("Savings goal was not found.");
        return ServiceResult<SavingsGoalProgress>.Success(ToProgress(goal, await contributions.GetTotalForGoalAsync(savingsGoalId, cancellationToken)));
    }, cancellationToken);

    public Task<ServiceResult<SavingsGoalProgress>> UpdateGoalAsync(int savingsGoalId, string name, long targetAmountInCents,
        DateTime? targetDate = null, CancellationToken cancellationToken = default) => SafeAsync(async () =>
    {
        var error = ValidateGoal(name, targetAmountInCents);
        if (error is not null) return ServiceResult<SavingsGoalProgress>.Failure("Savings goal details are invalid.", error);
        var goal = await goals.GetByIdForUpdateAsync(savingsGoalId, cancellationToken);
        if (goal is null) return ServiceResult<SavingsGoalProgress>.Failure("Savings goal was not found.");
        goal.Name = name.Trim(); goal.TargetAmountInCents = targetAmountInCents; goal.TargetDate = targetDate;
        await goals.UpdateAsync(goal, cancellationToken);
        return ServiceResult<SavingsGoalProgress>.Success(ToProgress(goal, await contributions.GetTotalForGoalAsync(savingsGoalId, cancellationToken)), "Savings goal updated.");
    }, cancellationToken);

    public Task<ServiceResult<bool>> DeleteGoalAsync(int savingsGoalId, CancellationToken cancellationToken = default) => SafeAsync(async () =>
    {
        var goal = await goals.GetByIdForUpdateAsync(savingsGoalId, cancellationToken);
        if (goal is null) return ServiceResult<bool>.Failure("Savings goal was not found.");
        if (await contributions.HasContributionsForGoalAsync(savingsGoalId, cancellationToken))
            return ServiceResult<bool>.Failure("Savings goal cannot be deleted because it has contributions.");
        await goals.DeleteAsync(goal, cancellationToken);
        return ServiceResult<bool>.Success(true, "Savings goal deleted.");
    }, cancellationToken);

    public async Task<ServiceResult<SavingsContribution>> RecordContributionAsync(int savingsGoalId, int walletId,
        long amountInCents, string? description = null, DateTime? contributionDate = null,
        CancellationToken cancellationToken = default)
    {
        if (savingsGoalId <= 0 || walletId <= 0) return ServiceResult<SavingsContribution>.Failure("A valid savings goal and wallet are required.");
        if (amountInCents <= 0) return ServiceResult<SavingsContribution>.Failure("Amount must be greater than zero.", "Amount must be positive.");
        description = string.IsNullOrWhiteSpace(description) ? null : description.Trim();
        if (description?.Length > 500) return ServiceResult<SavingsContribution>.Failure("Description is too long.", "Description must be 500 characters or fewer.");

        try
        {
            await using var dbTransaction = await dbContext.Database.BeginTransactionAsync(cancellationToken);
            try
            {
                var goal = await goals.GetByIdAsync(savingsGoalId, cancellationToken);
                if (goal is null) return await RollbackFailure(dbTransaction, "Savings goal was not found.");
                var contributed = await contributions.GetTotalForGoalAsync(savingsGoalId, cancellationToken);
                var remaining = Math.Max(0m, (decimal)goal.TargetAmountInCents - contributed);
                if (remaining <= 0m)
                    return await RollbackFailure(dbTransaction, "Savings goal is complete.",
                        "This savings goal is complete and cannot receive additional contributions.");
                if (amountInCents > remaining)
                    return await RollbackFailure(dbTransaction, "Contribution exceeds the remaining goal amount.",
                        "Contribution cannot exceed the amount remaining to reach this goal.");
                var wallet = await wallets.GetByIdForUpdateAsync(walletId, cancellationToken);
                if (wallet is null) return await RollbackFailure(dbTransaction, "Wallet was not found.");
                if (wallet.BalanceInCents < amountInCents)
                    return await RollbackFailure(dbTransaction, "Wallet balance is insufficient.", "Amount exceeds available wallet balance.");

                var contribution = new SavingsContribution
                {
                    SavingsGoalId = savingsGoalId,
                    WalletId = walletId,
                    AmountInCents = amountInCents,
                    ContributionDate = contributionDate ?? DateTime.UtcNow,
                    Description = description
                };
                wallet.BalanceInCents -= amountInCents;
                wallet.UpdatedAt = DateTime.UtcNow;
                await contributions.AddAsync(contribution, cancellationToken);
                await wallets.UpdateAsync(wallet, cancellationToken);
                await dbTransaction.CommitAsync(cancellationToken);
                return ServiceResult<SavingsContribution>.Success(contribution, "Savings contribution recorded.");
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
            dbContext.ChangeTracker.Clear(); logger.LogError(ex, "Could not record savings contribution.");
            return ServiceResult<SavingsContribution>.Failure("Savings contribution could not be saved.");
        }
        catch (Exception ex)
        {
            dbContext.ChangeTracker.Clear(); logger.LogError(ex, "Could not record savings contribution.");
            return ServiceResult<SavingsContribution>.Failure("Savings operation could not be completed.");
        }
    }

    public Task<ServiceResult<IReadOnlyList<SavingsContribution>>> GetContributionsAsync(int savingsGoalId,
        CancellationToken cancellationToken = default) => SafeAsync(async () =>
    {
        if (await goals.GetByIdAsync(savingsGoalId, cancellationToken) is null)
            return ServiceResult<IReadOnlyList<SavingsContribution>>.Failure("Savings goal was not found.");
        return ServiceResult<IReadOnlyList<SavingsContribution>>.Success(await contributions.GetForGoalAsync(savingsGoalId, cancellationToken));
    }, cancellationToken);

    private static string? ValidateGoal(string name, long amount) =>
        string.IsNullOrWhiteSpace(name) ? "Name is required." : name.Trim().Length > 100 ? "Name must be 100 characters or fewer." : amount <= 0 ? "Target amount must be greater than zero." : null;

    private static SavingsGoalProgress ToProgress(SavingsGoal goal, long total)
    {
        var remaining = Math.Max(0m, (decimal)goal.TargetAmountInCents - total);
        return new(goal, total, (long)remaining, (decimal)total * 100m / goal.TargetAmountInCents);
    }

    private async Task<ServiceResult<T>> SafeAsync<T>(Func<Task<ServiceResult<T>>> action, CancellationToken ct)
    {
        try { ct.ThrowIfCancellationRequested(); return await action(); }
        catch (OperationCanceledException) when (ct.IsCancellationRequested) { throw; }
        catch (DbUpdateException ex) { logger.LogError(ex, "Savings database operation failed."); return ServiceResult<T>.Failure("Savings data could not be saved."); }
        catch (Exception ex) { logger.LogError(ex, "Savings operation failed."); return ServiceResult<T>.Failure("Savings operation could not be completed."); }
    }

    private static async Task<ServiceResult<SavingsContribution>> RollbackFailure(
        Microsoft.EntityFrameworkCore.Storage.IDbContextTransaction transaction, string message, params string[] errors)
    {
        await transaction.RollbackAsync(CancellationToken.None);
        return ServiceResult<SavingsContribution>.Failure(message, errors);
    }
}
