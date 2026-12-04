using Microsoft.EntityFrameworkCore;
using WalletSurvivalManagement.Web.Models;

namespace WalletSurvivalManagement.Web.Data;

public sealed class ApplicationDbContext(DbContextOptions<ApplicationDbContext> options)
    : DbContext(options)
{
    public DbSet<Wallet> Wallets => Set<Wallet>();

    public DbSet<Transaction> Transactions => Set<Transaction>();

    public DbSet<Budget> Budgets => Set<Budget>();

    public DbSet<SavingsGoal> SavingsGoals => Set<SavingsGoal>();

    public DbSet<SavingsContribution> SavingsContributions => Set<SavingsContribution>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.Entity<Wallet>(entity =>
        {
            entity.ToTable(table => table.HasCheckConstraint(
                "CK_Wallets_BalanceInCents_NonNegative",
                "\"BalanceInCents\" >= 0"));

            entity.HasKey(wallet => wallet.WalletId);
            entity.Property(wallet => wallet.Name).HasMaxLength(100).IsRequired();

            entity.HasMany(wallet => wallet.Transactions)
                .WithOne(transaction => transaction.Wallet)
                .HasForeignKey(transaction => transaction.WalletId)
                .IsRequired()
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasMany(wallet => wallet.SavingsContributions)
                .WithOne(contribution => contribution.Wallet)
                .HasForeignKey(contribution => contribution.WalletId)
                .IsRequired()
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<Transaction>(entity =>
        {
            entity.ToTable(table =>
            {
                table.HasCheckConstraint(
                    "CK_Transactions_AmountInCents_Positive",
                    "\"AmountInCents\" > 0");
                table.HasCheckConstraint("CK_Transactions_Type_Valid", "\"Type\" IN (1, 2)");
            });

            entity.HasKey(transaction => transaction.TransactionId);
            entity.Property(transaction => transaction.Type).HasConversion<int>().IsRequired();
            entity.Property(transaction => transaction.Category).HasMaxLength(100).IsRequired();
            entity.Property(transaction => transaction.Description).HasMaxLength(500);
        });

        modelBuilder.Entity<Budget>(entity =>
        {
            entity.ToTable(table =>
            {
                table.HasCheckConstraint(
                    "CK_Budgets_AmountLimitInCents_Positive",
                    "\"AmountLimitInCents\" > 0");
                table.HasCheckConstraint("CK_Budgets_DateRange", "\"EndDate\" >= \"StartDate\"");
            });

            entity.HasKey(budget => budget.BudgetId);
            entity.Property(budget => budget.Name).HasMaxLength(100).IsRequired();
            entity.Property(budget => budget.Category).HasMaxLength(100).IsRequired();
        });

        modelBuilder.Entity<SavingsGoal>(entity =>
        {
            entity.ToTable(table => table.HasCheckConstraint(
                "CK_SavingsGoals_TargetAmountInCents_Positive",
                "\"TargetAmountInCents\" > 0"));

            entity.HasKey(goal => goal.SavingsGoalId);
            entity.Property(goal => goal.Name).HasMaxLength(100).IsRequired();

            entity.HasMany(goal => goal.Contributions)
                .WithOne(contribution => contribution.SavingsGoal)
                .HasForeignKey(contribution => contribution.SavingsGoalId)
                .IsRequired()
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<SavingsContribution>(entity =>
        {
            entity.ToTable(table => table.HasCheckConstraint(
                "CK_SavingsContributions_AmountInCents_Positive",
                "\"AmountInCents\" > 0"));

            entity.HasKey(contribution => contribution.ContributionId);
            entity.Property(contribution => contribution.Description).HasMaxLength(500);
        });
    }
}
