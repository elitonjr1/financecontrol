using Microsoft.EntityFrameworkCore;
using FinanceControl.Models;

namespace FinanceControl.Data
{
    public class FinancasDbContext : DbContext
    {
        public FinancasDbContext(DbContextOptions<FinancasDbContext> options)
            : base(options) { }

        public DbSet<Transaction> Transactions { get; set; }
        public DbSet<Account> Accounts { get; set; }
        public DbSet<User> Users { get; set; }
        public DbSet<Category> Categories { get; set; }
        public DbSet<CategoryRule> CategoryRules { get; set; }
        public DbSet<SavingsGoal> SavingsGoals { get; set; }
        public DbSet<CategoryBudget> CategoryBudgets { get; set; }
        public DbSet<BudgetAlert> BudgetAlerts { get; set; }
        public DbSet<PushSubscription> PushSubscriptions { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.Entity<Transaction>(b =>
            {
                b.HasOne<Category>()
                    .WithMany()
                    .HasForeignKey(t => t.CategoryId)
                    .OnDelete(DeleteBehavior.SetNull);

                b.HasIndex(t => new { t.ExternalId, t.AccountId }).IsUnique();
            });

            modelBuilder.Entity<Category>(b =>
            {
                b.Property(c => c.Name).IsRequired();
                b.Property(c => c.Kind).IsRequired();
                b.HasOne<User>().WithMany().HasForeignKey(c => c.UserId).OnDelete(DeleteBehavior.Cascade);
                b.HasIndex(c => new { c.UserId, c.Name }).IsUnique();
            });

            modelBuilder.Entity<CategoryRule>(b =>
            {
                b.Property(r => r.Pattern).IsRequired();
                b.HasOne<User>().WithMany().HasForeignKey(r => r.UserId).OnDelete(DeleteBehavior.Cascade);
                b.HasOne<Category>().WithMany().HasForeignKey(r => r.CategoryId).OnDelete(DeleteBehavior.Cascade);
            });

            modelBuilder.Entity<SavingsGoal>(b =>
            {
                b.HasOne<User>().WithMany().HasForeignKey(g => g.UserId).OnDelete(DeleteBehavior.Cascade);
                b.HasIndex(g => g.UserId).IsUnique();
            });

            modelBuilder.Entity<CategoryBudget>(b =>
            {
                b.HasOne<User>().WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Cascade);
                b.HasOne<Category>().WithMany().HasForeignKey(x => x.CategoryId).OnDelete(DeleteBehavior.Cascade);
                b.HasIndex(x => new { x.UserId, x.Year, x.Month, x.CategoryId }).IsUnique();
            });

            modelBuilder.Entity<PushSubscription>(b =>
            {
                b.Property(x => x.Endpoint).IsRequired();
                b.HasOne<User>().WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Cascade);
                b.HasIndex(x => x.Endpoint).IsUnique();
            });

            modelBuilder.Entity<BudgetAlert>(b =>
            {
                b.HasOne<User>().WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Cascade);
                b.HasOne<Category>().WithMany().HasForeignKey(x => x.CategoryId).OnDelete(DeleteBehavior.Cascade);
                b.HasIndex(x => new { x.UserId, x.CategoryId, x.Year, x.Month, x.Threshold }).IsUnique();
            });
        }
    }
}
