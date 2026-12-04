using WalletSurvivalManagement.Web.Algorithms;
using WalletSurvivalManagement.Web.DataStructures;
using WalletSurvivalManagement.Web.Models;
using Xunit;

namespace WalletSurvivalManagement.Tests;

public sealed class DataStructuresAndAlgorithmsTests
{
    [Fact]
    public void TransactionList_Adds_Returns_Filters_And_Removes_In_Memory()
    {
        var list = new TransactionList();
        var income = Make(1, TransactionType.Income, 900, "Pay");
        var expense = Make(2, TransactionType.Expense, 200, "Food");
        list.Add(income);
        list.Add(expense);
        Assert.Equal(2, list.Count);
        Assert.Equal(2, list.GetAll().Count);
        Assert.Single(list.GetByType(TransactionType.Expense));
        Assert.Single(list.Filter(t => t.AmountInCents > 500));

        var returned = list.GetAll();
        Assert.IsType<Transaction[]>(returned);
        ((Transaction[])returned)[0] = Make(3, TransactionType.Expense, 1, "Changed copy");
        Assert.Equal(1, list.GetAll()[0].TransactionId);
        Assert.True(list.Remove(expense));
        Assert.Single(list.GetAll());
    }

    [Fact]
    public void ExpenseDictionary_Groups_Categories_And_Ignores_Income()
    {
        var totals = new ExpenseDictionary();
        Assert.True(totals.AddExpense(Make(1, TransactionType.Expense, 125, "  Food ")));
        Assert.True(totals.AddExpense(Make(2, TransactionType.Expense, 75, "food")));
        Assert.False(totals.AddExpense(Make(3, TransactionType.Income, 100_000, "Food")));

        Assert.Equal(200, totals.GetTotalForCategory(" FOOD "));
        Assert.Equal(200, totals.GetOverallTotal());
        Assert.Single(totals.GetCategoryTotals());
        Assert.Equal(200, totals.GetCategoryTotals()["fOoD"]);
    }

    [Fact]
    public void TransactionStack_Uses_Lifo_And_Snapshot_Does_Not_Consume_Items()
    {
        var stack = new TransactionStack();
        Assert.True(stack.IsEmpty);
        Assert.Throws<InvalidOperationException>(() => stack.Peek());
        Assert.Throws<InvalidOperationException>(() => stack.Pop());
        var first = Make(1, TransactionType.Income, 100, "Pay");
        var second = Make(2, TransactionType.Expense, 20, "Food");
        stack.Push(first);
        stack.Push(second);
        Assert.Equal(2, stack.Peek().TransactionId);
        Assert.Equal(new[] { 2, 1 }, stack.GetRecentTransactions().Select(t => t.TransactionId));
        Assert.Equal(2, stack.Count);
        Assert.Equal(2, stack.Pop().TransactionId);
        Assert.Equal(1, stack.Pop().TransactionId);
        Assert.True(stack.IsEmpty);
    }

    [Fact]
    public void SearchingAlgorithm_Finds_Id_Category_And_Description_Without_Case_Sensitivity()
    {
        var transactions = new[]
        {
            Make(10, TransactionType.Expense, 500, "Food", "Market groceries"),
            Make(11, TransactionType.Income, 2_000, "Salary", "June pay")
        };
        var search = new SearchingAlgorithm();
        Assert.Equal(10, search.FindById(transactions, 10)!.TransactionId);
        Assert.Null(search.FindById(transactions, 99));
        Assert.Single(search.FindByCategory(transactions, " fOoD "));
        Assert.Single(search.FindByKeyword(transactions, "GROCERIES"));
        Assert.Single(search.FindByKeyword(transactions, "salary"));
        Assert.Empty(search.FindByKeyword(transactions, "absent"));
    }

    [Fact]
    public void SortingAlgorithm_Sorts_All_Keys_And_Does_Not_Mutate_Original()
    {
        var first = Make(1, TransactionType.Expense, 300, "A", date: new DateTime(2026, 3, 2));
        var second = Make(2, TransactionType.Expense, 100, "B", date: new DateTime(2026, 3, 3));
        var third = Make(3, TransactionType.Expense, 200, "C", date: new DateTime(2026, 3, 1));
        var original = new[] { first, second, third };
        var algorithm = new SortingAlgorithm();

        Assert.Equal(new[] { 2, 3, 1 }, algorithm.Sort(original, TransactionSortOrder.AmountAscending).Select(t => t.TransactionId));
        Assert.Equal(new[] { 1, 3, 2 }, algorithm.Sort(original, TransactionSortOrder.AmountDescending).Select(t => t.TransactionId));
        Assert.Equal(new[] { 3, 1, 2 }, algorithm.Sort(original, TransactionSortOrder.DateAscending).Select(t => t.TransactionId));
        Assert.Equal(new[] { 2, 1, 3 }, algorithm.Sort(original, TransactionSortOrder.DateDescending).Select(t => t.TransactionId));
        Assert.Equal(new[] { 1, 2, 3 }, original.Select(t => t.TransactionId));
        Assert.Empty(algorithm.Sort(Array.Empty<Transaction>(), TransactionSortOrder.DateAscending));
        Assert.Equal(2, Assert.Single(algorithm.Sort(new[] { second }, TransactionSortOrder.AmountDescending)).TransactionId);
    }

    [Fact]
    public void ExpenseGroupingAlgorithm_Groups_Expenses_And_Excludes_Income()
    {
        var grouped = new ExpenseGroupingAlgorithm().GroupByCategory(new[]
        {
            Make(1, TransactionType.Expense, 100, "Transport"),
            Make(2, TransactionType.Expense, 250, " transport "),
            Make(3, TransactionType.Expense, 400, "Food"),
            Make(4, TransactionType.Income, 99_999, "Food")
        });

        Assert.Equal(350, grouped["TRANSPORT"]);
        Assert.Equal(400, grouped["food"]);
        Assert.Equal(750, grouped.Values.Sum());
    }

    [Fact]
    public void BudgetCalculationAlgorithm_Handles_Empty_Consumed_Over_And_Zero_Budgets()
    {
        var algorithm = new BudgetCalculationAlgorithm();
        var normal = algorithm.Calculate(10_000, 2_500);
        Assert.Equal(10_000, normal.TotalBudgetInCents);
        Assert.Equal(2_500, normal.TotalSpendingInCents);
        Assert.Equal(7_500, normal.RemainingBudgetInCents);
        Assert.Equal(25m, normal.UsagePercentage);
        Assert.Equal(0, normal.OverBudgetAmountInCents);

        Assert.Equal(0, algorithm.Calculate(10_000, 0).TotalSpendingInCents);
        var consumed = algorithm.Calculate(10_000, 10_000);
        Assert.Equal(0, consumed.RemainingBudgetInCents);
        Assert.Equal(100m, consumed.UsagePercentage);
        var over = algorithm.Calculate(10_000, 12_500);
        Assert.Equal(-2_500, over.RemainingBudgetInCents);
        Assert.Equal(125m, over.UsagePercentage);
        Assert.Equal(2_500, over.OverBudgetAmountInCents);
        Assert.Null(algorithm.Calculate(0, 50).UsagePercentage);
        Assert.Equal(50, algorithm.Calculate(0, 50).OverBudgetAmountInCents);
    }

    [Fact]
    public void SurvivalCalculationAlgorithm_Handles_Normal_And_Unavailable_Cases()
    {
        var algorithm = new SurvivalCalculationAlgorithm();
        var normal = algorithm.Calculate(10_000, 6_000, 3);
        Assert.True(normal.IsAvailable);
        Assert.Equal(2_000m, normal.AverageDailyExpenseInCents);
        Assert.Equal(5m, normal.EstimatedSurvivalDays);
        Assert.Equal(0m, algorithm.Calculate(0, 6_000, 3).EstimatedSurvivalDays);
        Assert.False(algorithm.Calculate(10_000, 0, 3).IsAvailable);
        Assert.False(algorithm.Calculate(10_000, 5_000, 0).IsAvailable);
        Assert.False(algorithm.Calculate(-1, 5_000, 3).IsAvailable);
        Assert.False(algorithm.Calculate(1_000, -5, 3).IsAvailable);
        Assert.False(algorithm.Calculate(1_000, 5, -3).IsAvailable);
    }

    private static Transaction Make(int id, TransactionType type, long amount, string category,
        string? description = null, DateTime? date = null) => new()
    {
        TransactionId = id,
        WalletId = 1,
        Type = type,
        AmountInCents = amount,
        Category = category,
        Description = description,
        TransactionDate = date ?? DateTime.UtcNow
    };
}
