using WalletSurvivalManagement.Web.Models;
using WalletSurvivalManagement.Web.Repositories.Interfaces;
using WalletSurvivalManagement.Web.Services.Interfaces;
using WalletSurvivalManagement.Web.Algorithms;
using WalletSurvivalManagement.Web.DataStructures;

namespace WalletSurvivalManagement.Web.Services.Implementations;

public sealed class TransactionService(
    ITransactionRepository transactions,
    TransactionList transactionList,
    TransactionStack transactionStack,
    SearchingAlgorithm searching,
    SortingAlgorithm sorting,
    ILogger<TransactionService> logger) : ITransactionService
{
    public async Task<ServiceResult<PagedResult<Transaction>>> GetHistoryAsync(TransactionFilter filter,
        CancellationToken cancellationToken = default)
    {
        if (filter is null) return ServiceResult<PagedResult<Transaction>>.Failure("A filter is required.");
        if (filter.Type.HasValue && !Enum.IsDefined(filter.Type.Value))
            return ServiceResult<PagedResult<Transaction>>.Failure("Transaction type is invalid.");
        if (filter.WalletId is <= 0) return ServiceResult<PagedResult<Transaction>>.Failure("Wallet ID must be positive.");
        if (filter.StartDate.HasValue && filter.EndDate.HasValue && filter.StartDate > filter.EndDate)
            return ServiceResult<PagedResult<Transaction>>.Failure("Date range is invalid.", "Start date must not be after end date.");
        if (filter.Keyword?.Length > 100) return ServiceResult<PagedResult<Transaction>>.Failure("Search text must be 100 characters or fewer.");
        if (filter.PageNumber < 1 || filter.PageNumber > 1_000_000 || filter.PageSize < 1 || filter.PageSize > 100)
            return ServiceResult<PagedResult<Transaction>>.Failure("Pagination values are invalid.", "Page must be 1 or greater and page size must be between 1 and 100.");

        try
        {
            var (items, count) = await transactions.GetPageAsync(filter, cancellationToken);
            transactionList.Replace(items);
            return ServiceResult<PagedResult<Transaction>>.Success(new(transactionList.GetAll(), count, filter.PageNumber, filter.PageSize));
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested) { throw; }
        catch (Exception ex)
        {
            logger.LogError(ex, "Could not retrieve transaction history.");
            return ServiceResult<PagedResult<Transaction>>.Failure("Transaction history could not be retrieved.");
        }
    }

    public async Task<ServiceResult<Transaction>> GetByIdAsync(int transactionId, CancellationToken cancellationToken = default)
    {
        if (transactionId <= 0) return ServiceResult<Transaction>.Failure("Transaction ID must be positive.");
        try
        {
            var transaction = await transactions.GetByIdAsync(transactionId, cancellationToken);
            return transaction is null ? ServiceResult<Transaction>.Failure("Transaction was not found.") : ServiceResult<Transaction>.Success(transaction);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested) { throw; }
        catch (Exception ex)
        {
            logger.LogError(ex, "Could not retrieve transaction {TransactionId}.", transactionId);
            return ServiceResult<Transaction>.Failure("Transaction could not be retrieved.");
        }
    }

    public async Task<ServiceResult<IReadOnlyList<Transaction>>> GetRecentActivityAsync(
        int count = 10, CancellationToken cancellationToken = default)
    {
        if (count is < 1 or > 100)
            return ServiceResult<IReadOnlyList<Transaction>>.Failure("Recent activity count must be between 1 and 100.");
        try
        {
            var (items, _) = await transactions.GetPageAsync(new TransactionFilter { PageNumber = 1, PageSize = count }, cancellationToken);
            transactionStack.Clear();
            for (var index = items.Count - 1; index >= 0; index--) transactionStack.Push(items[index]);
            return ServiceResult<IReadOnlyList<Transaction>>.Success(transactionStack.GetRecentTransactions());
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested) { throw; }
        catch (Exception ex)
        {
            logger.LogError(ex, "Could not retrieve recent transaction activity.");
            return ServiceResult<IReadOnlyList<Transaction>>.Failure("Recent activity could not be retrieved.");
        }
    }

    public Task<ServiceResult<IReadOnlyList<Transaction>>> SortHistoryAsync(TransactionFilter filter,
        TransactionSortOrder sortOrder, CancellationToken cancellationToken = default) =>
        ProcessPageAsync(filter, cancellationToken, items => sorting.Sort(items, sortOrder));

    public Task<ServiceResult<Transaction>> SearchByIdAsync(int transactionId, TransactionFilter filter,
        CancellationToken cancellationToken = default) => ProcessSingleSearchAsync(
            filter, cancellationToken, items => searching.FindById(items, transactionId),
            "Transaction was not found on the selected history page.");

    public Task<ServiceResult<IReadOnlyList<Transaction>>> SearchByCategoryAsync(string category,
        TransactionFilter filter, CancellationToken cancellationToken = default) =>
        ProcessPageAsync(filter, cancellationToken, items => searching.FindByCategory(items, category));

    public Task<ServiceResult<IReadOnlyList<Transaction>>> SearchByKeywordAsync(string keyword,
        TransactionFilter filter, CancellationToken cancellationToken = default) =>
        ProcessPageAsync(filter, cancellationToken, items => searching.FindByKeyword(items, keyword));

    private async Task<ServiceResult<IReadOnlyList<Transaction>>> ProcessPageAsync(
        TransactionFilter filter,
        CancellationToken cancellationToken,
        Func<IReadOnlyList<Transaction>, IReadOnlyList<Transaction>> process)
    {
        var validation = ValidateFilter(filter);
        if (validation is not null) return ServiceResult<IReadOnlyList<Transaction>>.Failure(validation);
        try
        {
            var (items, _) = await transactions.GetPageAsync(filter, cancellationToken);
            transactionList.Replace(items);
            return ServiceResult<IReadOnlyList<Transaction>>.Success(process(transactionList.GetAll()));
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested) { throw; }
        catch (Exception ex)
        {
            logger.LogError(ex, "Could not process the requested transaction page.");
            return ServiceResult<IReadOnlyList<Transaction>>.Failure("Transaction page could not be processed.");
        }
    }

    private async Task<ServiceResult<Transaction>> ProcessSingleSearchAsync(
        TransactionFilter filter,
        CancellationToken cancellationToken,
        Func<IReadOnlyList<Transaction>, Transaction?> process,
        string notFoundMessage)
    {
        if (filter is null) return ServiceResult<Transaction>.Failure("A filter is required.");
        var validation = ValidateFilter(filter);
        if (validation is not null) return ServiceResult<Transaction>.Failure(validation);
        try
        {
            var (items, _) = await transactions.GetPageAsync(filter, cancellationToken);
            transactionList.Replace(items);
            var match = process(transactionList.GetAll());
            return match is null ? ServiceResult<Transaction>.Failure(notFoundMessage) : ServiceResult<Transaction>.Success(match);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested) { throw; }
        catch (Exception ex)
        {
            logger.LogError(ex, "Could not search transaction history.");
            return ServiceResult<Transaction>.Failure("Transaction search could not be completed.");
        }
    }

    private static string? ValidateFilter(TransactionFilter filter)
    {
        if (filter is null) return "A filter is required.";
        if (filter.Type.HasValue && !Enum.IsDefined(filter.Type.Value)) return "Transaction type is invalid.";
        if (filter.WalletId is <= 0) return "Wallet ID must be positive.";
        if (filter.StartDate.HasValue && filter.EndDate.HasValue && filter.StartDate > filter.EndDate) return "Date range is invalid.";
        if (filter.Keyword?.Length > 100) return "Search text must be 100 characters or fewer.";
        if (filter.PageNumber < 1 || filter.PageNumber > 1_000_000 || filter.PageSize < 1 || filter.PageSize > 100) return "Pagination values are invalid.";
        return null;
    }
}
