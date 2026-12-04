using System.Collections.ObjectModel;
using WalletSurvivalManagement.Web.Models;

namespace WalletSurvivalManagement.Web.DataStructures;

/// <summary>Accumulates expense cents by normalized, case-insensitive category.</summary>
public sealed class ExpenseDictionary
{
    private readonly Dictionary<string, long> _totals = new(StringComparer.OrdinalIgnoreCase);

    public void AddExpense(string category, long amountInCents)
    {
        var normalized = NormalizeCategory(category);
        if (amountInCents <= 0) throw new ArgumentOutOfRangeException(nameof(amountInCents), "Expense amount must be positive.");
        _totals[normalized] = checked(_totals.GetValueOrDefault(normalized) + amountInCents);
    }

    /// <summary>Income is ignored; only valid Expense transactions are accumulated.</summary>
    public bool AddExpense(Transaction transaction)
    {
        ArgumentNullException.ThrowIfNull(transaction);
        if (transaction.Type != TransactionType.Expense) return false;
        AddExpense(transaction.Category, transaction.AmountInCents);
        return true;
    }

    public long GetTotalForCategory(string category) => _totals.GetValueOrDefault(NormalizeCategory(category));

    public IReadOnlyDictionary<string, long> GetCategoryTotals() =>
        new ReadOnlyDictionary<string, long>(new Dictionary<string, long>(_totals, StringComparer.OrdinalIgnoreCase));

    public long GetOverallTotal() => _totals.Values.Aggregate(0L, (total, value) => checked(total + value));

    private static string NormalizeCategory(string category)
    {
        var normalized = category?.Trim() ?? string.Empty;
        if (normalized.Length == 0) throw new ArgumentException("Category is required.", nameof(category));
        return normalized;
    }
}
