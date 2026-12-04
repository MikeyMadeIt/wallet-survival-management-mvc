using WalletSurvivalManagement.Web.Models;
using WalletSurvivalManagement.Web.Services;
using WalletSurvivalManagement.Web.Services.Interfaces;

namespace WalletSurvivalManagement.Web.Controllers;

public sealed class ExpenseController(
    IExpenseService expenses,
    ITransactionService history,
    IWalletService wallets) : FinancialRecordsControllerBase(history, wallets)
{
    protected override TransactionType RecordType => TransactionType.Expense;
    protected override string RecordTypeName => "Expense";
    protected override string ControllerName => "Expense";

    protected override Task<ServiceResult<Transaction>> RecordAsync(
        int walletId, long amountInCents, string category, string? description,
        DateTime transactionDate, CancellationToken cancellationToken) =>
        expenses.RecordAsync(walletId, amountInCents, category, description, transactionDate, cancellationToken);
}
