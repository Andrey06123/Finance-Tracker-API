using FinanceTracker.Application.Abstractions;
using FinanceTracker.Domain.Entities;
using FinanceTracker.Domain.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace FinanceTracker.Infrastructure.Persistence.Seeding;

/// <summary>
/// Creates a demo user with accounts, categories, about six months of transactions and budgets.
/// Runs only in Development (see DatabaseInitializer) and only once.
/// </summary>
public sealed class DemoDataSeeder(AppDbContext db, IPasswordHasher passwordHasher, TimeProvider timeProvider, ILogger<DemoDataSeeder> logger)
{
    public const string DemoEmail = "demo@financetracker.local";
    public const string DemoPassword = "Demo1234!";

    public async Task SeedAsync(CancellationToken cancellationToken = default)
    {
        if (await db.Users.AnyAsync(u => u.Email == DemoEmail, cancellationToken))
        {
            return;
        }

        DateTime now = timeProvider.GetUtcNow().UtcDateTime;
        DateOnly today = DateOnly.FromDateTime(now);
        var user = new User
        {
            Id = Guid.NewGuid(),
            Email = DemoEmail,
            FullName = "Demo User",
            PasswordHash = passwordHasher.Hash(DemoPassword),
            CreatedAt = now,
        };

        Account wallet = NewAccount(user, "Wallet", AccountType.Cash, 1_500m);
        Account card = NewAccount(user, "Main card", AccountType.BankCard, 2_500m);
        Account savings = NewAccount(user, "Savings", AccountType.Savings, 10_000m);

        Category salary = NewCategory(user, "Salary", CategoryType.Income, "#2E7D32");
        Category freelance = NewCategory(user, "Freelance", CategoryType.Income, "#00897B");
        Category interest = NewCategory(user, "Interest", CategoryType.Income, "#43A047");
        Category groceries = NewCategory(user, "Groceries", CategoryType.Expense, "#F57C00");
        Category rent = NewCategory(user, "Rent", CategoryType.Expense, "#C62828");
        Category transport = NewCategory(user, "Transport", CategoryType.Expense, "#1565C0");
        Category restaurants = NewCategory(user, "Restaurants", CategoryType.Expense, "#AD1457");
        Category entertainment = NewCategory(user, "Entertainment", CategoryType.Expense, "#6A1B9A");
        Category utilities = NewCategory(user, "Utilities", CategoryType.Expense, "#455A64");

        var transactions = new List<Transaction>();
        var random = new Random(2024);

        void Add(Account account, Category category, decimal amount, DateOnly date, string note)
        {
            if (date > today)
            {
                return;
            }

            var transaction = new Transaction
            {
                Id = Guid.NewGuid(),
                UserId = user.Id,
                AccountId = account.Id,
                CategoryId = category.Id,
                Amount = amount,
                Type = category.Type,
                Date = date,
                Note = note,
            };
            account.Balance += transaction.BalanceEffect;
            transactions.Add(transaction);
        }

        decimal Random(int min, int max) => Math.Round(min + (decimal)random.NextDouble() * (max - min), 2);

        var firstMonth = new DateOnly(today.Year, today.Month, 1).AddMonths(-5);
        for (int m = 0; m < 6; m++)
        {
            DateOnly month = firstMonth.AddMonths(m);
            Add(card, salary, 3_200m, month, "Monthly salary");
            Add(card, rent, 950m, month.AddDays(2), "Apartment rent");
            Add(card, utilities, Random(90, 160), month.AddDays(9), "Electricity, water, internet");
            Add(savings, interest, Random(20, 30), month.AddDays(27), "Savings interest");
            if (m % 2 == 1)
            {
                Add(card, freelance, Random(300, 900), month.AddDays(17), "Website project");
            }

            for (int week = 0; week < 4; week++)
            {
                DateOnly day = month.AddDays(week * 7 + 4);
                Add(week % 2 == 0 ? card : wallet, groceries, Random(45, 130), day, "Supermarket");
                Add(card, transport, Random(15, 40), day.AddDays(1), "Fuel / public transport");
            }

            Add(card, restaurants, Random(30, 90), month.AddDays(12), "Dinner out");
            Add(wallet, restaurants, Random(10, 35), month.AddDays(20), "Lunch");
            Add(card, entertainment, Random(15, 80), month.AddDays(22), "Cinema / streaming");
        }

        var thisMonth = new DateOnly(today.Year, today.Month, 1);
        var budgets = new List<Budget>();
        foreach (DateOnly month in new[] { thisMonth.AddMonths(-1), thisMonth })
        {
            budgets.Add(NewBudget(user, groceries, month, 400m));
            budgets.Add(NewBudget(user, restaurants, month, 120m));
            budgets.Add(NewBudget(user, transport, month, 130m));
            budgets.Add(NewBudget(user, entertainment, month, 50m));
        }

        db.Users.Add(user);
        db.Accounts.AddRange(wallet, card, savings);
        db.Categories.AddRange(salary, freelance, interest, groceries, rent, transport, restaurants, entertainment, utilities);
        db.Transactions.AddRange(transactions);
        db.Budgets.AddRange(budgets);
        await db.SaveChangesAsync(cancellationToken);

        logger.LogInformation(
            "Seeded demo user {Email} with {Transactions} transactions (password: {Password}).",
            DemoEmail,
            transactions.Count,
            DemoPassword);
    }

    private static Account NewAccount(User user, string name, AccountType type, decimal balance) =>
        new() { Id = Guid.NewGuid(), UserId = user.Id, Name = name, Type = type, Currency = "EUR", Balance = balance };

    private static Category NewCategory(User user, string name, CategoryType type, string color) =>
        new() { Id = Guid.NewGuid(), UserId = user.Id, Name = name, Type = type, Color = color };

    private static Budget NewBudget(User user, Category category, DateOnly month, decimal limit) =>
        new() { Id = Guid.NewGuid(), UserId = user.Id, CategoryId = category.Id, Year = month.Year, Month = month.Month, LimitAmount = limit };
}
