using Microsoft.EntityFrameworkCore;
using WalletSurvivalManagement.Web.Data;
using WalletSurvivalManagement.Web.Models;
using WalletSurvivalManagement.Web.Repositories.Interfaces;

namespace WalletSurvivalManagement.Web.Repositories.Implementations;

public sealed class TransactionRepository(ApplicationDbContext dbContext) : ITransactionRepository
{
    public Task<Transaction?> GetByIdAsync(int transactionId, CancellationToken cancellationToken = default) =>
        dbContext.Transactions.AsNoTracking()
            .Include(transaction => transaction.Wallet)
            .SingleOrDefaultAsync(transaction => transaction.TransactionId == transactionId, cancellationToken);

    public async Task<(IReadOnlyList<Transaction> Items, int TotalCount)> GetPageAsync(
        TransactionFilter filter,
        CancellationToken cancellationToken = default)
    {
        var query = ApplyFilters(dbContext.Transactions.AsNoTracking(), filter);
        var totalCount = await query.CountAsync(cancellationToken);
        var offset = (long)(filter.PageNumber - 1) * filter.PageSize;

        if (offset > int.MaxValue)
        {
            return (Array.Empty<Transaction>(), totalCount);
        }

        var items = await query
            .OrderByDescending(transaction => transaction.TransactionDate)
            .ThenByDescending(transaction => transaction.TransactionId)
            .Skip((int)offset)
            .Take(filter.PageSize)
            .ToListAsync(cancellationToken);

        return (items, totalCount);
    }

    public async Task<long> GetExpenseTotalAsync(
        string category,
        DateTime startDate,
        DateTime endDate,
        CancellationToken cancellationToken = default)
    {
        var start = startDate.Date;
        var inclusiveEnd = endDate.Date;
        var query = dbContext.Transactions.AsNoTracking().Where(transaction =>
            transaction.Type == TransactionType.Expense &&
            EF.Functions.Collate(transaction.Category, "NOCASE") == category &&
            transaction.TransactionDate >= start);

        if (inclusiveEnd < DateTime.MaxValue.Date)
        {
            query = query.Where(transaction => transaction.TransactionDate < inclusiveEnd.AddDays(1));
        }
        else
        {
            query = query.Where(transaction => transaction.TransactionDate <= DateTime.MaxValue);
        }

        return await query.SumAsync(transaction => (long?)transaction.AmountInCents, cancellationToken) ?? 0L;
    }

    public async Task<long> GetExpenseTotalForWalletAsync(
        int walletId,
        DateTime startDate,
        DateTime endDate,
        CancellationToken cancellationToken = default)
    {
        var (start, exclusiveEnd) = DateBounds(startDate, endDate);
        var query = dbContext.Transactions.AsNoTracking().Where(transaction =>
            transaction.Type == TransactionType.Expense &&
            transaction.WalletId == walletId &&
            transaction.TransactionDate >= start);
        if (exclusiveEnd.HasValue)
        {
            query = query.Where(transaction => transaction.TransactionDate < exclusiveEnd.Value);
        }
        else
        {
            query = query.Where(transaction => transaction.TransactionDate <= DateTime.MaxValue);
        }

        return await query.SumAsync(transaction => (long?)transaction.AmountInCents, cancellationToken) ?? 0L;
    }

    public async Task<IReadOnlyDictionary<int, long>> GetExpenseTotalsByWalletAsync(
        DateTime startDate, DateTime endDate, CancellationToken cancellationToken = default)
    {
        var (start, exclusiveEnd) = DateBounds(startDate, endDate);
        var query = dbContext.Transactions.AsNoTracking().Where(transaction =>
            transaction.Type == TransactionType.Expense && transaction.TransactionDate >= start);
        if (exclusiveEnd.HasValue) query = query.Where(transaction => transaction.TransactionDate < exclusiveEnd.Value);
        else query = query.Where(transaction => transaction.TransactionDate <= DateTime.MaxValue);
        return await query.GroupBy(transaction => transaction.WalletId)
            .Select(group => new { WalletId = group.Key, Total = group.Sum(transaction => transaction.AmountInCents) })
            .ToDictionaryAsync(group => group.WalletId, group => group.Total, cancellationToken);
    }

    public async Task<long> GetTransactionTotalAsync(
        TransactionType type,
        DateTime startDate,
        DateTime endDate,
        CancellationToken cancellationToken = default)
    {
        var (start, exclusiveEnd) = DateBounds(startDate, endDate);
        var query = dbContext.Transactions.AsNoTracking().Where(transaction =>
            transaction.Type == type && transaction.TransactionDate >= start);
        if (exclusiveEnd.HasValue)
        {
            query = query.Where(transaction => transaction.TransactionDate < exclusiveEnd.Value);
        }
        else
        {
            query = query.Where(transaction => transaction.TransactionDate <= DateTime.MaxValue);
        }

        return await query.SumAsync(transaction => (long?)transaction.AmountInCents, cancellationToken) ?? 0L;
    }

    public async Task<IReadOnlyList<Transaction>> GetExpensesAsync(
        int? walletId = null,
        DateTime? startDate = null,
        DateTime? endDate = null,
        CancellationToken cancellationToken = default)
    {
        var query = dbContext.Transactions.AsNoTracking()
            .Where(transaction => transaction.Type == TransactionType.Expense);
        if (walletId.HasValue)
        {
            query = query.Where(transaction => transaction.WalletId == walletId.Value);
        }
        if (startDate.HasValue)
        {
            query = query.Where(transaction => transaction.TransactionDate >= startDate.Value.Date);
        }
        if (endDate.HasValue)
        {
            var inclusiveEnd = endDate.Value.Date;
            query = inclusiveEnd < DateTime.MaxValue.Date
                ? query.Where(transaction => transaction.TransactionDate < inclusiveEnd.AddDays(1))
                : query.Where(transaction => transaction.TransactionDate <= DateTime.MaxValue);
        }

        return await query.OrderBy(transaction => transaction.TransactionDate)
            .ThenBy(transaction => transaction.TransactionId)
            .ToListAsync(cancellationToken);
    }

    public async Task AddAsync(Transaction transaction, CancellationToken cancellationToken = default)
    {
        dbContext.Transactions.Add(transaction);
        await dbContext.SaveChangesAsync(cancellationToken);
    }

    private static IQueryable<Transaction> ApplyFilters(
        IQueryable<Transaction> query,
        TransactionFilter filter)
    {
        if (filter.Type.HasValue)
        {
            query = query.Where(transaction => transaction.Type == filter.Type.Value);
        }

        if (filter.WalletId.HasValue)
        {
            query = query.Where(transaction => transaction.WalletId == filter.WalletId.Value);
        }

        if (!string.IsNullOrWhiteSpace(filter.Category))
        {
            var category = filter.Category.Trim();
            query = query.Where(transaction =>
                EF.Functions.Collate(transaction.Category, "NOCASE") == category);
        }

        if (!string.IsNullOrWhiteSpace(filter.Keyword))
        {
            var keyword = filter.Keyword.Trim();
            query = query.Where(transaction =>
                EF.Functions.Like(transaction.Category, $"%{keyword}%") ||
                (transaction.Description != null && EF.Functions.Like(transaction.Description, $"%{keyword}%")));
        }

        if (filter.StartDate.HasValue)
        {
            query = query.Where(transaction => transaction.TransactionDate >= filter.StartDate.Value.Date);
        }

        if (filter.EndDate.HasValue)
        {
            var inclusiveEnd = filter.EndDate.Value.Date;
            query = inclusiveEnd < DateTime.MaxValue.Date
                ? query.Where(transaction => transaction.TransactionDate < inclusiveEnd.AddDays(1))
                : query.Where(transaction => transaction.TransactionDate <= DateTime.MaxValue);
        }

        return query;
    }

    private static (DateTime Start, DateTime? ExclusiveEnd) DateBounds(DateTime startDate, DateTime endDate)
    {
        var start = startDate.Date;
        var inclusiveEnd = endDate.Date;
        return (start, inclusiveEnd < DateTime.MaxValue.Date ? inclusiveEnd.AddDays(1) : null);
    }
}
