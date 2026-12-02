using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace FinanceTracker.Infrastructure.Persistence;

/// <summary>
/// Used only by the EF Core tools (dotnet ef migrations ...). Creating migrations does not connect to the database;
/// "dotnet ef database update" uses FINANCE_TRACKER_DESIGN_CONNECTION when set.
/// </summary>
public sealed class AppDbContextFactory : IDesignTimeDbContextFactory<AppDbContext>
{
    public AppDbContext CreateDbContext(string[] args)
    {
        string connectionString = Environment.GetEnvironmentVariable("FINANCE_TRACKER_DESIGN_CONNECTION")
            ?? "Host=localhost;Port=5432;Database=finance_tracker;Username=postgres;Password=postgres";

        var options = new DbContextOptionsBuilder<AppDbContext>();
        DependencyInjection.ConfigureDbContext(options, connectionString);
        return new AppDbContext(options.Options);
    }
}
