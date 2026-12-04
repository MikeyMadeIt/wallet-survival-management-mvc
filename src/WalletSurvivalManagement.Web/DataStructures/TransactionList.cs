using WalletSurvivalManagement.Web.Models;

namespace WalletSurvivalManagement.Web.DataStructures;

/// <summary>Provides a safe, in-memory List view of transactions for filtering and processing.</summary>
public sealed class TransactionList
{
    private List<Transaction> _transactions = [];

    public TransactionList() { }

    public TransactionList(IEnumerable<Transaction> transactions) => Replace(transactions);

    public int Count => _transactions.Count;

    public void Add(Transaction transaction)
    {
        ArgumentNullException.ThrowIfNull(transaction);
        _transactions.Add(transaction);
    }

    /// <summary>Removes only the in-memory item. No repository or database operation is performed.</summary>
    public bool Remove(Transaction transaction) => _transactions.Remove(transaction);

    public void Replace(IEnumerable<Transaction> transactions)
    {
        ArgumentNullException.ThrowIfNull(transactions);
        _transactions = transactions.ToList();
    }

    public IReadOnlyList<Transaction> GetAll() => _transactions.ToArray();

    public IReadOnlyList<Transaction> Filter(Func<Transaction, bool> predicate)
    {
        ArgumentNullException.ThrowIfNull(predicate);
        return _transactions.Where(predicate).ToArray();
    }

    public IReadOnlyList<Transaction> GetByType(TransactionType type) =>
        _transactions.Where(transaction => transaction.Type == type).ToArray();
}
