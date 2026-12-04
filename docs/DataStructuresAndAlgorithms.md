# Phase 4: Data Structures and Algorithms

All money in these components is `long` integer cents. Sorting and calculations operate on in-memory records and do not write to SQLite. Repositories remain the only layer that queries persisted financial data.

## Data structures

### `TransactionList`

`TransactionList` uses a `List<Transaction>` for a working set. `Add`, `Remove`, `GetAll`, `Filter`, and `GetByType` support service-side processing. Read methods return copied arrays; `Remove` only removes an item from this in-memory list and cannot delete a database row.

Example: a page containing Pay (Income) and Groceries (Expense) can be filtered to only its Expense transactions. Filtering takes O(n) time; adding and removing by reference are O(1) amortized and O(n), respectively. Copying a view takes O(n) time and space.

Integrated in `TransactionService.GetHistoryAsync`, search, and sort operations. The service loads a repository page before applying an in-memory operation.

### `ExpenseDictionary`

`ExpenseDictionary` stores category totals in `Dictionary<string, long>` with an ordinal case-insensitive comparer. It trims category whitespace, ignores Income transactions, and uses checked addition. Adding or looking up a category is average O(1); worst case is O(n) under hash collisions. Reading all totals copies the dictionary in O(k), where k is the number of categories.

Example: Expenses of ₱100.00 in ` Food ` and ₱25.50 in `food` produce one Food total of 12,550 cents. An Income transaction categorized as Food is excluded.

Integrated through `ExpenseGroupingAlgorithm` in `ExpenseService.GetCategoryTotalsAsync`.

### `TransactionStack`

`TransactionStack` uses `Stack<Transaction>` for an ephemeral Last-In, First-Out recent-activity view. `Push`, `Pop`, and `Peek` are O(1); taking a recent-activity snapshot is O(n) time and space. An empty `Pop` or `Peek` follows the .NET `Stack<T>` behavior and throws `InvalidOperationException`.

Example: pushing an older ₱100 expense and then a newer ₱50 expense makes the ₱50 item appear first in the snapshot. Popping it changes only this temporary stack. It does not reverse, remove, or alter persistent transaction history. The stack is rebuilt from repository data for each recent-activity request and is not an undo log.

Integrated in `TransactionService.GetRecentActivityAsync`.

## Algorithms

### `SearchingAlgorithm`

`FindById` checks items in sequence and returns the first matching transaction or `null`. Category and keyword searches return all matches and compare text case-insensitively. A keyword matches category or description. These linear searches take O(n) time; they use O(1) auxiliary space for ID search and O(m) result space for m text matches.

The service applies search to the page selected by `TransactionFilter` (default: 50 rows). Search therefore intentionally has page scope; use page filters and page numbers to inspect another part of history. The ordinary `GetByIdAsync` method remains the direct database lookup across all history.

### `SortingAlgorithm`

`SortingAlgorithm` implements stable Bubble Sort with real adjacent comparisons and swaps. It supports amount ascending/descending and date ascending/descending. It sorts a copied array, preserving the input collection and stored records. Worst and average time are O(n²), best time is O(n) if the input is already ordered due to early exit; copying needs O(n) space.

Example: amounts `[300, 100, 200]` cents become `[100, 200, 300]` for ascending order. Integrated in `TransactionService.SortHistoryAsync`, over the selected paged history.

### `ExpenseGroupingAlgorithm`

This algorithm walks the supplied transactions once and delegates accumulation to `ExpenseDictionary`. Runtime is average O(n) for n transactions (worst case may rise with dictionary hash collisions); space is O(k) for k categories. It groups only Expense records and normalizes category casing and whitespace through the dictionary.

Example: Food expenses of 1,000 and 250 cents group to 1,250; a Food Income is ignored. Integrated in `ExpenseService.GetCategoryTotalsAsync`. Savings contributions are stored separately and never enter the transaction query.

### `BudgetCalculationAlgorithm`

`Calculate(budgetLimitInCents, spendingInCents)` returns the limit, spending, signed remaining balance, usage percentage, and over-budget amount. It uses O(1) time and space. Percentages use `decimal`; cents remain integer values. A zero budget has no defined percentage (`null`), while over-budget spending still yields an over-budget amount.

Example: a 10,000-cent limit and 12,500-cent expense total gives -2,500 cents remaining, 125%, and 2,500 cents over budget. Integrated in `BudgetService` after the repository sums qualifying expenses for the budget category/date range.

### `SurvivalCalculationAlgorithm`

`Calculate(balance, expenses, observationDays)` calculates average daily expense as `decimal(expenses) / observationDays` and estimated days as `decimal(balance) / average`. It takes O(1) time and space. Negative inputs, a zero observation period, and no expenses return an unavailable result without division by zero. Zero available balance with a valid expense history estimates zero days.

`FinancialReportService.EstimateSurvivalAsync` requires the caller to provide both observation dates. The service counts calendar days inclusively and sums that wallet's expense transactions within those dates. No arbitrary history length is assumed. The estimate describes historical spending only and is not a guarantee of future spending.

Example: a 10,000-cent balance and 6,000 cents of expenses over 3 observed days gives an average of 2,000 cents/day and an estimate of 5 days.
