using Deed.Application.Auth;
using Deed.Application.Capitals.Queries.GetPeriodTotals;
using Deed.Application.Capitals.Specifications;
using Deed.Domain.Entities;
using Deed.Domain.Repositories;
using FluentAssertions;
using NSubstitute;

namespace Deed.Tests.Unit.Capitals.Queries;

public sealed class GetCapitalPeriodTotalsQueryHandlerTests
{
    private readonly ICapitalRepository _repository = Substitute.For<ICapitalRepository>();
    private readonly IUser _user = Substitute.For<IUser>();

    private readonly GetCapitalPeriodTotalsQueryHandler _handler;

    public GetCapitalPeriodTotalsQueryHandlerTests()
    {
        _user.Id.Returns("testuser");
        _handler = new GetCapitalPeriodTotalsQueryHandler(_user, _repository);
    }

    [Fact]
    public async Task Handle_ShouldMapTotalsAndPassThePeriodToTheRepository()
    {
        // Arrange
        var start = new DateTime(2026, 11, 1, 0, 0, 0, DateTimeKind.Utc);
        var end = new DateTime(2026, 12, 1, 0, 0, 0, DateTimeKind.Utc);
        _repository
            .GetPeriodTotalsAsync(Arg.Any<ISpecification<Capital>>(), Arg.Any<DateTimeOffset?>(), Arg.Any<DateTimeOffset?>(), Arg.Any<CancellationToken>())
            .Returns([new CapitalPeriodTotals(7, 1m, 2m, 3m, 4m)]);

        // Act
        var result = await _handler.Handle(new GetCapitalPeriodTotalsQuery(start, end), CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        var response = result.Value.Should().ContainSingle().Subject;
        response.CapitalId.Should().Be(7);
        response.Income.Should().Be(1m);
        response.Expense.Should().Be(2m);
        response.TransferIn.Should().Be(3m);
        response.TransferOut.Should().Be(4m);
        await _repository.Received(1).GetPeriodTotalsAsync(
            Arg.Any<CapitalsByQueryParamsSpecification>(),
            new DateTimeOffset(start),
            new DateTimeOffset(end),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldPassNullPeriodWhenNoRangeIsGiven()
    {
        // Arrange
        _repository
            .GetPeriodTotalsAsync(Arg.Any<ISpecification<Capital>>(), Arg.Any<DateTimeOffset?>(), Arg.Any<DateTimeOffset?>(), Arg.Any<CancellationToken>())
            .Returns([]);

        // Act
        var result = await _handler.Handle(new GetCapitalPeriodTotalsQuery(), CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Value.Should().BeEmpty();
        await _repository.Received(1).GetPeriodTotalsAsync(Arg.Any<ISpecification<Capital>>(), null, null, Arg.Any<CancellationToken>());
    }
}
