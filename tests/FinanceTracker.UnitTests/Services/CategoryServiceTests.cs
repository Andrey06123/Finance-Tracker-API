using FinanceTracker.Application.Abstractions;
using FinanceTracker.Application.Abstractions.Persistence;
using FinanceTracker.Application.Categories;
using FinanceTracker.Application.Common;
using FinanceTracker.Domain.Entities;
using FinanceTracker.Domain.Enums;
using FinanceTracker.UnitTests.TestDoubles;
using FluentValidation;
using Moq;

namespace FinanceTracker.UnitTests.Services;

public class CategoryServiceTests
{
    private readonly Mock<ICategoryRepository> categories = new();
    private readonly Mock<IUnitOfWork> unitOfWork = TestMocks.UnitOfWork();
    private readonly CategoryService service;
    private readonly Category food = new() { Id = Guid.NewGuid(), UserId = TestMocks.UserId, Name = "Food", Type = CategoryType.Expense, Color = "#FF0000" };

    public CategoryServiceTests()
    {
        categories.Setup(r => r.GetAsync(TestMocks.UserId, food.Id, It.IsAny<CancellationToken>())).ReturnsAsync(food);
        service = new CategoryService(
            categories.Object,
            unitOfWork.Object,
            TestMocks.CurrentUser().Object,
            new CreateCategoryRequestValidator(),
            new UpdateCategoryRequestValidator());
    }

    [Fact]
    public async Task Create_normalizes_color()
    {
        CategoryDto result = await service.CreateAsync(new CreateCategoryRequest("Travel", CategoryType.Expense, "#a1b2c3"));

        Assert.Equal("#A1B2C3", result.Color);
        categories.Verify(r => r.Add(It.Is<Category>(c => c.UserId == TestMocks.UserId && c.Name == "Travel")), Times.Once);
    }

    [Fact]
    public async Task Create_with_duplicate_name_throws_conflict()
    {
        categories.Setup(r => r.NameExistsAsync(TestMocks.UserId, "Food", CategoryType.Expense, null, It.IsAny<CancellationToken>())).ReturnsAsync(true);

        await Assert.ThrowsAsync<ConflictException>(() => service.CreateAsync(new CreateCategoryRequest("Food", CategoryType.Expense, "#FF0000")));
    }

    [Theory]
    [InlineData("red")]
    [InlineData("#FFF")]
    [InlineData("#GGGGGG")]
    public async Task Create_with_invalid_color_throws_validation(string color)
    {
        await Assert.ThrowsAsync<ValidationException>(() => service.CreateAsync(new CreateCategoryRequest("Travel", CategoryType.Expense, color)));
    }

    [Fact]
    public async Task Changing_type_of_used_category_throws_conflict()
    {
        categories.Setup(r => r.IsInUseAsync(food.Id, It.IsAny<CancellationToken>())).ReturnsAsync(true);

        await Assert.ThrowsAsync<ConflictException>(() => service.UpdateAsync(food.Id, new UpdateCategoryRequest("Food", CategoryType.Income, "#FF0000")));
        Assert.Equal(CategoryType.Expense, food.Type);
    }

    [Fact]
    public async Task Renaming_used_category_is_allowed()
    {
        categories.Setup(r => r.IsInUseAsync(food.Id, It.IsAny<CancellationToken>())).ReturnsAsync(true);

        CategoryDto result = await service.UpdateAsync(food.Id, new UpdateCategoryRequest("Groceries", CategoryType.Expense, "#00FF00"));

        Assert.Equal("Groceries", result.Name);
    }

    [Fact]
    public async Task Delete_used_category_throws_conflict()
    {
        categories.Setup(r => r.IsInUseAsync(food.Id, It.IsAny<CancellationToken>())).ReturnsAsync(true);

        await Assert.ThrowsAsync<ConflictException>(() => service.DeleteAsync(food.Id));
        categories.Verify(r => r.Remove(It.IsAny<Category>()), Times.Never);
    }
}
