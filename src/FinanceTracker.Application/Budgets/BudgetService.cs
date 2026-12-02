using FinanceTracker.Application.Abstractions;
using FinanceTracker.Application.Abstractions.Persistence;
using FinanceTracker.Application.Common;
using FinanceTracker.Domain.Entities;
using FinanceTracker.Domain.Enums;
using FluentValidation;

namespace FinanceTracker.Application.Budgets;

public interface IBudgetService
{
    Task<IReadOnlyList<BudgetDto>> ListAsync(int? year, int? month, CancellationToken cancellationToken = default);

    Task<BudgetDto> GetAsync(Guid id, CancellationToken cancellationToken = default);

    Task<BudgetDto> CreateAsync(CreateBudgetRequest request, CancellationToken cancellationToken = default);

    Task<BudgetDto> UpdateAsync(Guid id, UpdateBudgetRequest request, CancellationToken cancellationToken = default);

    Task DeleteAsync(Guid id, CancellationToken cancellationToken = default);

    /// <summary>Spent amount vs. limit for every budget of the month.</summary>
    Task<BudgetStatusResponse> GetStatusAsync(YearMonthQuery query, CancellationToken cancellationToken = default);
}

public sealed class BudgetService(
    IBudgetRepository budgets,
    ICategoryRepository categories,
    ITransactionRepository transactions,
    IUnitOfWork unitOfWork,
    ICurrentUser currentUser,
    IValidator<CreateBudgetRequest> createValidator,
    IValidator<UpdateBudgetRequest> updateValidator,
    IValidator<YearMonthQuery> periodValidator) : IBudgetService
{
    public async Task<IReadOnlyList<BudgetDto>> ListAsync(int? year, int? month, CancellationToken cancellationToken = default)
    {
        IReadOnlyList<Budget> list = await budgets.ListAsync(currentUser.UserId, year, month, cancellationToken);
        return list.Select(BudgetDto.From).ToList();
    }

    public async Task<BudgetDto> GetAsync(Guid id, CancellationToken cancellationToken = default) =>
        BudgetDto.From(await FindAsync(id, cancellationToken));

    public async Task<BudgetDto> CreateAsync(CreateBudgetRequest request, CancellationToken cancellationToken = default)
    {
        await createValidator.ValidateAndThrowAsync(request, cancellationToken);

        Category category = await GetExpenseCategoryAsync(request.CategoryId, cancellationToken);
        await EnsureUniqueAsync(request.CategoryId, request.Year, request.Month, null, cancellationToken);

        var budget = new Budget
        {
            Id = Guid.NewGuid(),
            UserId = currentUser.UserId,
            CategoryId = category.Id,
            Category = category,
            Month = request.Month,
            Year = request.Year,
            LimitAmount = request.LimitAmount,
        };

        budgets.Add(budget);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return BudgetDto.From(budget);
    }

    public async Task<BudgetDto> UpdateAsync(Guid id, UpdateBudgetRequest request, CancellationToken cancellationToken = default)
    {
        await updateValidator.ValidateAndThrowAsync(request, cancellationToken);

        Budget budget = await FindAsync(id, cancellationToken);
        Category category = await GetExpenseCategoryAsync(request.CategoryId, cancellationToken);
        await EnsureUniqueAsync(request.CategoryId, request.Year, request.Month, budget.Id, cancellationToken);

        budget.CategoryId = category.Id;
        budget.Category = category;
        budget.Month = request.Month;
        budget.Year = request.Year;
        budget.LimitAmount = request.LimitAmount;

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return BudgetDto.From(budget);
    }

    public async Task DeleteAsync(Guid id, CancellationToken cancellationToken = default)
    {
        Budget budget = await FindAsync(id, cancellationToken);
        budgets.Remove(budget);
        await unitOfWork.SaveChangesAsync(cancellationToken);
    }

    public async Task<BudgetStatusResponse> GetStatusAsync(YearMonthQuery query, CancellationToken cancellationToken = default)
    {
        await periodValidator.ValidateAndThrowAsync(query, cancellationToken);

        Guid userId = currentUser.UserId;
        IReadOnlyList<Budget> monthBudgets = await budgets.ListAsync(userId, query.Year, query.Month, cancellationToken);
        IReadOnlyList<CategoryTotal> totals = await transactions.GetCategoryTotalsAsync(userId, query.FirstDay(), query.LastDay(), cancellationToken);

        Dictionary<Guid, decimal> spentByCategory = totals
            .Where(t => t.Type == CategoryType.Expense)
            .ToDictionary(t => t.CategoryId, t => t.Total);

        List<BudgetStatusItem> items = monthBudgets
            .Select(b =>
            {
                decimal spent = spentByCategory.GetValueOrDefault(b.CategoryId);
                decimal percent = b.LimitAmount == 0 ? 0 : Math.Round(spent / b.LimitAmount * 100, 2, MidpointRounding.AwayFromZero);
                return new BudgetStatusItem(
                    b.Id,
                    b.CategoryId,
                    b.Category?.Name ?? string.Empty,
                    b.Category?.Color ?? string.Empty,
                    b.LimitAmount,
                    spent,
                    b.LimitAmount - spent,
                    percent,
                    spent > b.LimitAmount);
            })
            .OrderByDescending(i => i.PercentUsed)
            .ThenBy(i => i.CategoryName)
            .ToList();

        return new BudgetStatusResponse(
            query.Year,
            query.Month,
            items.Sum(i => i.LimitAmount),
            items.Sum(i => i.Spent),
            items.Count(i => i.IsOverBudget),
            items);
    }

    private async Task<Category> GetExpenseCategoryAsync(Guid categoryId, CancellationToken cancellationToken)
    {
        Category? category = await categories.GetAsync(currentUser.UserId, categoryId, cancellationToken);
        if (category is null)
        {
            throw ValidationErrors.For(nameof(CreateBudgetRequest.CategoryId), "Category not found.");
        }

        if (category.Type != CategoryType.Expense)
        {
            throw ValidationErrors.For(nameof(CreateBudgetRequest.CategoryId), "Budgets can only be set for expense categories.");
        }

        return category;
    }

    private async Task EnsureUniqueAsync(Guid categoryId, int year, int month, Guid? excludeId, CancellationToken cancellationToken)
    {
        if (await budgets.ExistsAsync(currentUser.UserId, categoryId, year, month, excludeId, cancellationToken))
        {
            throw new ConflictException($"A budget for this category in {year}-{month:00} already exists.");
        }
    }

    private async Task<Budget> FindAsync(Guid id, CancellationToken cancellationToken) =>
        await budgets.GetAsync(currentUser.UserId, id, cancellationToken) ?? throw new NotFoundException("Budget", id);
}
