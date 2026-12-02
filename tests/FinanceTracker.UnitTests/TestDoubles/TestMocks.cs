using FinanceTracker.Application.Abstractions;
using Moq;

namespace FinanceTracker.UnitTests.TestDoubles;

internal static class TestMocks
{
    public static readonly Guid UserId = Guid.Parse("11111111-1111-1111-1111-111111111111");

    public static Mock<ICurrentUser> CurrentUser(Guid? userId = null)
    {
        var mock = new Mock<ICurrentUser>();
        mock.SetupGet(u => u.UserId).Returns(userId ?? UserId);
        return mock;
    }

    /// <summary>Unit of work whose ExecuteInTransactionAsync simply runs the operation.</summary>
    public static Mock<IUnitOfWork> UnitOfWork()
    {
        var mock = new Mock<IUnitOfWork>();
        mock.Setup(u => u.SaveChangesAsync(It.IsAny<CancellationToken>())).ReturnsAsync(1);
        mock.Setup(u => u.ExecuteInTransactionAsync(It.IsAny<Func<CancellationToken, Task>>(), It.IsAny<CancellationToken>()))
            .Returns((Func<CancellationToken, Task> operation, CancellationToken ct) => operation(ct));
        return mock;
    }
}
