using FinanceTracker.Domain.Entities;
using FinanceTracker.Domain.Enums;

namespace FinanceTracker.Application.Categories;

public sealed record CategoryDto(Guid Id, string Name, CategoryType Type, string Color)
{
    public static CategoryDto From(Category category) => new(category.Id, category.Name, category.Type, category.Color);
}

public sealed record CreateCategoryRequest(string Name, CategoryType Type, string Color);

public sealed record UpdateCategoryRequest(string Name, CategoryType Type, string Color);
