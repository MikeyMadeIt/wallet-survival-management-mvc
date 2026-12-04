using WalletSurvivalManagement.Web.Models;

namespace WalletSurvivalManagement.Web.Repositories.Interfaces;

public sealed record TransactionFilter
{
    public TransactionType? Type { get; init; }
    public int? WalletId { get; init; }
    public string? Category { get; init; }
    public string? Keyword { get; init; }
    public DateTime? StartDate { get; init; }
    public DateTime? EndDate { get; init; }
    public int PageNumber { get; init; } = 1;
    public int PageSize { get; init; } = 50;
}
