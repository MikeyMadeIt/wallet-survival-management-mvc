using WalletSurvivalManagement.Web.Models;

namespace WalletSurvivalManagement.Web.DataStructures;

/// <summary>Maintains ephemeral LIFO activity. Pop never changes persistent transaction history.</summary>
public sealed class TransactionStack
{
    private readonly Stack<Transaction> _stack = new();

    public int Count => _stack.Count;
    public bool IsEmpty => _stack.Count == 0;

    public void Push(Transaction transaction)
    {
        ArgumentNullException.ThrowIfNull(transaction);
        _stack.Push(transaction);
    }

    public Transaction Pop() => _stack.Pop();
    public Transaction Peek() => _stack.Peek();
    public void Clear() => _stack.Clear();

    /// <summary>Returns newest first without removing anything from this stack.</summary>
    public IReadOnlyList<Transaction> GetRecentTransactions() => _stack.ToArray();
}
