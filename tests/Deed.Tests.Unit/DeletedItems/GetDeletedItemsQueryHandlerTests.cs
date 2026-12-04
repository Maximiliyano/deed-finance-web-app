using Deed.Application.Abstractions.Settings;
using Deed.Application.Auth;
using Deed.Application.DeletedItems;
using Deed.Application.DeletedItems.Queries.GetAll;
using Deed.Domain.Entities;
using Deed.Domain.Enums;
using Deed.Domain.Providers;
using Deed.Domain.Repositories;
using FluentAssertions;
using Microsoft.Extensions.Options;
using NSubstitute;

namespace Deed.Tests.Unit.DeletedItems;

public sealed class GetDeletedItemsQueryHandlerTests
{
    private static readonly DateTimeOffset Now = new(2026, 11, 30, 12, 0, 0, TimeSpan.Zero);

    private readonly IDeletedItemRepository _repositoryMock = Substitute.For<IDeletedItemRepository>();
    private readonly IDateTimeProvider _clockMock = Substitute.For<IDateTimeProvider>();
    private readonly IUser _userMock = Substitute.For<IUser>();

    private readonly GetDeletedItemsQueryHandler _handler;

    public GetDeletedItemsQueryHandlerTests()
    {
        _userMock.Id.Returns("testUser");
        _clockMock.UtcNow.Returns(Now);

        _handler = new GetDeletedItemsQueryHandler(
            _repositoryMock,
            _clockMock,
            Options.Create(new SoftDeleteSettings { RetentionMonths = 6, MaxItemsPerKind = 300 }),
            _userMock);
    }

    [Fact]
    public async Task Handle_ShouldAskOnlyForRecordsInsideTheRetentionPeriod()
    {
        // Arrange
        Returns(new DeletedRecords([], [], [], [], [], [], [], []));

        // Act
        var result = await _handler.Handle(new GetDeletedItemsQuery(), CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Value.RetentionMonths.Should().Be(6);
        result.Value.Items.Should().BeEmpty();

        await _repositoryMock.Received(1).GetAsync("testUser", Now.AddMonths(-6), 300, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldMergeKindsNewestFirstAndSetExpiry()
    {
        // Arrange
        var capital = new Capital(1) { Name = "Cash", Balance = 10, Currency = CurrencyType.UAH, IsDeleted = true, DeletedAt = Now.AddDays(-1) };
        var goal = new Goal(2) { Title = "Trip", TargetAmount = 900, Currency = CurrencyType.EUR, IsDeleted = true, DeletedAt = Now.AddDays(-3) };
        var expense = new Expense(3)
        {
            Amount = 12,
            PaymentDate = Now,
            CategoryId = 4,
            CapitalId = 1,
            Capital = capital,
            Category = new Category(4) { Name = "Food", Type = CategoryType.Expenses },
            Purpose = "Lunch",
            IsDeleted = true,
            DeletedAt = Now.AddDays(-2)
        };

        Returns(new DeletedRecords([capital], [expense], [], [], [goal], [], [], []));

        // Act
        var result = await _handler.Handle(new GetDeletedItemsQuery(), CancellationToken.None);

        // Assert
        result.Value.Items.Select(i => i.Kind).Should().Equal("Capital", "Expense", "Goal");

        var item = result.Value.Items[1];
        item.Title.Should().Be("Lunch");
        item.Details.Should().Be("Food · Cash");
        item.Amount.Should().Be(12);
        item.Currency.Should().Be("UAH");
        item.Direction.Should().Be("Out");
        item.ExpiresAt.Should().Be(expense.DeletedAt!.Value.AddMonths(6));
    }

    [Fact]
    public async Task Handle_WhenCapitalOfAnExpenseIsDeleted_ShouldExplainWhyItCannotBeRestored()
    {
        // Arrange
        var capital = new Capital(1) { Name = "Cash", Balance = 10, Currency = CurrencyType.UAH, IsDeleted = true, DeletedAt = Now.AddDays(-1) };
        var expense = new Expense(3)
        {
            Amount = 12,
            PaymentDate = Now,
            CategoryId = 4,
            CapitalId = 1,
            Capital = capital,
            Category = new Category(4) { Name = "Food", Type = CategoryType.Expenses },
            IsDeleted = true,
            DeletedAt = Now.AddDays(-1)
        };

        Returns(new DeletedRecords([], [expense], [], [], [], [], [], []));

        // Act
        var result = await _handler.Handle(new GetDeletedItemsQuery(), CancellationToken.None);

        // Assert
        result.Value.Items.Should().ContainSingle()
            .Which.RestoreBlockedReason.Should().Be("Restore the capital \"Cash\" first.");
        result.Value.Items[0].Title.Should().Be("Food");
    }

    private void Returns(DeletedRecords records)
        => _repositoryMock
            .GetAsync("testUser", Arg.Any<DateTimeOffset>(), Arg.Any<int>(), Arg.Any<CancellationToken>())
            .Returns(records);
}
