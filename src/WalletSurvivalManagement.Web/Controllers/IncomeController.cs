using WalletSurvivalManagement.Web.Models;
using WalletSurvivalManagement.Web.Services;
using WalletSurvivalManagement.Web.Services.Interfaces;

namespace WalletSurvivalManagement.Web.Controllers;

public sealed class IncomeController(
    IIncomeService income,
    ITransactionService history,
    IWalletService wallets) : FinancialRecordsControllerBase(history, wallets)
{
    protected override TransactionType RecordType => TransactionType.Income;
    protected override string RecordTypeName => "Income";
    protected override string ControllerName => "Income";

    protected override Task<ServiceResult<Transaction>> RecordAsync(
        int walletId, long amountInCents, string category, string? description,
        DateTime transactionDate, CancellationToken cancellationToken) =>
        income.RecordAsync(walletId, amountInCents, category, description, transactionDate, cancellationToken);
}
