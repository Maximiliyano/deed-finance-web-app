using Deed.Application.Auth;
using Deed.Application.Goals.Commands.Delete;
using Deed.Application.Goals.Specifications;
using Deed.Domain.Entities;
using Deed.Domain.Enums;
using Deed.Domain.Errors;
using Deed.Domain.Repositories;
using FluentAssertions;
using NSubstitute;

namespace Deed.Tests.Unit.Goals.Commands;

public sealed class DeleteGoalCommandHandlerTests
{
    private readonly IGoalRepository _repositoryMock = Substitute.For<IGoalRepository>();
    private readonly IUnitOfWork _unitOfWorkMock = Substitute.For<IUnitOfWork>();
    private readonly IUser _userMock = Substitute.For<IUser>();

    private readonly DeleteGoalCommandHandler _handler;

    public DeleteGoalCommandHandlerTests()
    {
        _userMock.Id.Returns("testuser");
        _handler = new DeleteGoalCommandHandler(_repositoryMock, _unitOfWorkMock, _userMock);
    }

    [Fact]
    public async Task Handle_WhenGoalNotFound_ReturnsFailure()
    {
        // Arrange
        var command = new DeleteGoalCommand(99);
        _repositoryMock.GetAsync(Arg.Any<GoalByIdSpecification>()).Returns((Goal?)null);

        // Act
        var result = await _handler.Handle(command, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.Errors.Should().OnlyContain(e => e == DomainErrors.General.NotFound("goal"));
        _repositoryMock.Received(0).Delete(Arg.Any<Goal>());
        await _unitOfWorkMock.Received(0).SaveChangesAsync(Arg.Any<CancellationToken>());
    }
}
