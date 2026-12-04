using WalletSurvivalManagement.Web.DataStructures;
using WalletSurvivalManagement.Web.Models;

namespace WalletSurvivalManagement.Web.Algorithms;

/// <summary>Groups expense transactions in one pass using ExpenseDictionary (average O(1) category updates).</summary>
public sealed class ExpenseGroupingAlgorithm
{
    public IReadOnlyDictionary<string, long> GroupByCategory(IEnumerable<Transaction> transactions)
    {
        ArgumentNullException.ThrowIfNull(transactions);
        var totals = new ExpenseDictionary();
        foreach (var transaction in transactions) totals.AddExpense(transaction);
        return totals.GetCategoryTotals();
    }
}
