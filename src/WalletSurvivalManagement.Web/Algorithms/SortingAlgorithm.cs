using WalletSurvivalManagement.Web.Models;

namespace WalletSurvivalManagement.Web.Algorithms;

public enum TransactionSortOrder
{
    AmountAscending,
    AmountDescending,
    DateAscending,
    DateDescending
}

/// <summary>Stable Bubble Sort. Worst and average time O(n²), best time O(n) with early exit; O(n) copy space.</summary>
public sealed class SortingAlgorithm
{
    public IReadOnlyList<Transaction> Sort(IEnumerable<Transaction> transactions, TransactionSortOrder sortOrder)
    {
        ArgumentNullException.ThrowIfNull(transactions);
        var items = transactions.ToArray();
        if (!Enum.IsDefined(sortOrder)) throw new ArgumentOutOfRangeException(nameof(sortOrder));

        for (var end = items.Length - 1; end > 0; end--)
        {
            var swapped = false;
            for (var index = 0; index < end; index++)
            {
                if (!ShouldSwap(items[index], items[index + 1], sortOrder)) continue;
                (items[index], items[index + 1]) = (items[index + 1], items[index]);
                swapped = true;
            }
            if (!swapped) break;
        }

        return items;
    }

    private static bool ShouldSwap(Transaction left, Transaction right, TransactionSortOrder order) => order switch
    {
        TransactionSortOrder.AmountAscending => left.AmountInCents > right.AmountInCents,
        TransactionSortOrder.AmountDescending => left.AmountInCents < right.AmountInCents,
        TransactionSortOrder.DateAscending => left.TransactionDate > right.TransactionDate,
        TransactionSortOrder.DateDescending => left.TransactionDate < right.TransactionDate,
        _ => throw new ArgumentOutOfRangeException(nameof(order))
    };
}
