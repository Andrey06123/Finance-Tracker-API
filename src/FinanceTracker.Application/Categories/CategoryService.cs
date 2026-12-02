using FinanceTracker.Application.Abstractions;
using FinanceTracker.Application.Abstractions.Persistence;
using FinanceTracker.Application.Common;
using FinanceTracker.Domain.Entities;
using FinanceTracker.Domain.Enums;
using FluentValidation;

namespace FinanceTracker.Application.Categories;

public interface ICategoryService
{
    Task<IReadOnlyList<CategoryDto>> ListAsync(CategoryType? type, CancellationToken cancellationToken = default);

    Task<CategoryDto> GetAsync(Guid id, CancellationToken cancellationToken = default);

    Task<CategoryDto> CreateAsync(CreateCategoryRequest request, CancellationToken cancellationToken = default);

    Task<CategoryDto> UpdateAsync(Guid id, UpdateCategoryRequest request, CancellationToken cancellationToken = default);

    Task DeleteAsync(Guid id, CancellationToken cancellationToken = default);
}

public sealed class CategoryService(
    ICategoryRepository categories,
    IUnitOfWork unitOfWork,
    ICurrentUser currentUser,
    IValidator<CreateCategoryRequest> createValidator,
    IValidator<UpdateCategoryRequest> updateValidator) : ICategoryService
{
    public async Task<IReadOnlyList<CategoryDto>> ListAsync(CategoryType? type, CancellationToken cancellationToken = default)
    {
        IReadOnlyList<Category> list = await categories.ListAsync(currentUser.UserId, type, cancellationToken);
        return list.Select(CategoryDto.From).ToList();
    }

    public async Task<CategoryDto> GetAsync(Guid id, CancellationToken cancellationToken = default) =>
        CategoryDto.From(await FindAsync(id, cancellationToken));

    public async Task<CategoryDto> CreateAsync(CreateCategoryRequest request, CancellationToken cancellationToken = default)
    {
        await createValidator.ValidateAndThrowAsync(request, cancellationToken);

        string name = request.Name.Trim();
        await EnsureUniqueAsync(name, request.Type, null, cancellationToken);

        var category = new Category
        {
            Id = Guid.NewGuid(),
            UserId = currentUser.UserId,
            Name = name,
            Type = request.Type,
            Color = request.Color.ToUpperInvariant(),
        };

        categories.Add(category);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return CategoryDto.From(category);
    }

    public async Task<CategoryDto> UpdateAsync(Guid id, UpdateCategoryRequest request, CancellationToken cancellationToken = default)
    {
        await updateValidator.ValidateAndThrowAsync(request, cancellationToken);

        Category category = await FindAsync(id, cancellationToken);
        string name = request.Name.Trim();
        await EnsureUniqueAsync(name, request.Type, category.Id, cancellationToken);

        // Transactions must keep the type of their category, and budgets need expense categories.
        if (category.Type != request.Type && await categories.IsInUseAsync(category.Id, cancellationToken))
        {
            throw new ConflictException("The type of a category that has transactions or budgets cannot be changed.");
        }

        category.Name = name;
        category.Type = request.Type;
        category.Color = request.Color.ToUpperInvariant();

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return CategoryDto.From(category);
    }

    public async Task DeleteAsync(Guid id, CancellationToken cancellationToken = default)
    {
        Category category = await FindAsync(id, cancellationToken);
        if (await categories.IsInUseAsync(category.Id, cancellationToken))
        {
            throw new ConflictException("The category is used by transactions or budgets.");
        }

        categories.Remove(category);
        await unitOfWork.SaveChangesAsync(cancellationToken);
    }

    private async Task EnsureUniqueAsync(string name, CategoryType type, Guid? excludeId, CancellationToken cancellationToken)
    {
        if (await categories.NameExistsAsync(currentUser.UserId, name, type, excludeId, cancellationToken))
        {
            throw new ConflictException($"A {type.ToString().ToLowerInvariant()} category named '{name}' already exists.");
        }
    }

    private async Task<Category> FindAsync(Guid id, CancellationToken cancellationToken) =>
        await categories.GetAsync(currentUser.UserId, id, cancellationToken) ?? throw new NotFoundException("Category", id);
}
