using WalletSurvivalManagement.Web.Models;

namespace WalletSurvivalManagement.Web.Algorithms;

/// <summary>Linear transaction searches. Each search takes O(n) time and O(1) extra space.</summary>
public sealed class SearchingAlgorithm
{
    public Transaction? FindById(IEnumerable<Transaction> transactions, int transactionId)
    {
        ArgumentNullException.ThrowIfNull(transactions);
        foreach (var transaction in transactions)
            if (transaction.TransactionId == transactionId) return transaction;
        return null;
    }

    public IReadOnlyList<Transaction> FindByCategory(IEnumerable<Transaction> transactions, string category)
    {
        ArgumentNullException.ThrowIfNull(transactions);
        var normalized = category?.Trim() ?? string.Empty;
        return transactions.Where(transaction => string.Equals(
            transaction.Category.Trim(), normalized, StringComparison.OrdinalIgnoreCase)).ToArray();
    }

    public IReadOnlyList<Transaction> FindByKeyword(IEnumerable<Transaction> transactions, string keyword)
    {
        ArgumentNullException.ThrowIfNull(transactions);
        var normalized = keyword?.Trim() ?? string.Empty;
        if (normalized.Length == 0) return Array.Empty<Transaction>();
        return transactions.Where(transaction =>
            transaction.Category.Contains(normalized, StringComparison.OrdinalIgnoreCase) ||
            (transaction.Description?.Contains(normalized, StringComparison.OrdinalIgnoreCase) ?? false)).ToArray();
    }
}
