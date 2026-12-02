using FinanceTracker.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace FinanceTracker.Infrastructure.Persistence.Configurations;

internal sealed class BudgetConfiguration : IEntityTypeConfiguration<Budget>
{
    public void Configure(EntityTypeBuilder<Budget> builder)
    {
        builder.ToTable(t =>
        {
            t.HasCheckConstraint("ck_budgets_month", "month BETWEEN 1 AND 12");
            t.HasCheckConstraint("ck_budgets_limit_positive", "limit_amount > 0");
        });

        builder.HasKey(b => b.Id);
        builder.Property(b => b.LimitAmount).HasPrecision(18, 2);

        builder.HasOne(b => b.User)
            .WithMany(u => u.Budgets)
            .HasForeignKey(b => b.UserId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne(b => b.Category)
            .WithMany(c => c.Budgets)
            .HasForeignKey(b => b.CategoryId)
            .OnDelete(DeleteBehavior.NoAction);

        builder.HasIndex(b => new { b.UserId, b.CategoryId, b.Year, b.Month }).IsUnique();
        builder.HasIndex(b => new { b.UserId, b.Year, b.Month });
        builder.HasIndex(b => b.CategoryId);
    }
}
