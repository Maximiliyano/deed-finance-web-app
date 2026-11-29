using Deed.Application.Auth;
using Deed.Application.Capitals.Queries.GetReferences;
using Deed.Application.Capitals.Specifications;
using Deed.Domain.Entities;
using Deed.Domain.Errors;
using Deed.Domain.Repositories;
using FluentAssertions;
using NSubstitute;

namespace Deed.Tests.Unit.Capitals.Queries;

public sealed class GetCapitalReferencesQueryHandlerTests
{
    private readonly ICapitalRepository _repositoryMock = Substitute.For<ICapitalRepository>();
    private readonly IUser _userMock = Substitute.For<IUser>();

    private readonly GetCapitalReferencesQueryHandler _handler;

    public GetCapitalReferencesQueryHandlerTests()
    {
        _userMock.Id.Returns("testUser");
        _handler = new GetCapitalReferencesQueryHandler(_repositoryMock, _userMock);
    }

    [Fact]
    public async Task Handle_ReturnsTheCountsOfEveryLinkedRecord()
    {
        // Arrange
        _repositoryMock.AnyAsync(Arg.Any<CapitalByIdSpecification>(), Arg.Any<CancellationToken>()).Returns(true);
        _repositoryMock.GetReferenceCountsAsync(4, Arg.Any<CancellationToken>()).Returns(new CapitalReferenceCounts(1, 2, 3, 4, 5, 6, 7));

        // Act
        var result = await _handler.Handle(new GetCapitalReferencesQuery(4), CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Value.Expenses.Should().Be(1);
        result.Value.BankConnections.Should().Be(7);
        result.Value.Total.Should().Be(28);
    }

    [Fact]
    public async Task Handle_WhenCapitalIsNotTheUsers_ReturnsNotFound()
    {
        // Arrange
        _repositoryMock.AnyAsync(Arg.Any<CapitalByIdSpecification>(), Arg.Any<CancellationToken>()).Returns(false);

        // Act
        var result = await _handler.Handle(new GetCapitalReferencesQuery(4), CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.Errors.Should().OnlyContain(e => e == DomainErrors.General.NotFound("capital"));
        await _repositoryMock.DidNotReceive().GetReferenceCountsAsync(Arg.Any<int>(), Arg.Any<CancellationToken>());
    }
}
