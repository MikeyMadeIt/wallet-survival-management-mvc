using Microsoft.EntityFrameworkCore;

namespace WalletSurvivalManagement.Web.Data;

/// <summary>
/// Application database context. Entity sets will be added in Phase 2.
/// </summary>
public sealed class WalletDbContext(DbContextOptions<WalletDbContext> options)
    : DbContext(options);
