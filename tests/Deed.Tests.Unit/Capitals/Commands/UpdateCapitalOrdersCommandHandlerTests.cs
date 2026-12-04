using Deed.Application.Auth;
using Deed.Application.Capitals.Commands.UpdateOrders;
using Deed.Application.Capitals.Requests;
using Deed.Domain.Repositories;
using FluentAssertions;
using NSubstitute;

namespace Deed.Tests.Unit.Capitals.Commands;

public sealed class UpdateCapitalOrdersCommandHandlerTests
{
    private readonly ICapitalRepository _repositoryMock = Substitute.For<ICapitalRepository>();
    private readonly IUnitOfWork _unitOfWorkMock = Substitute.For<IUnitOfWork>();
    private readonly IUser _userMock = Substitute.For<IUser>();

    private readonly UpdateCapitalOrdersCommandHandler _handler;

    public UpdateCapitalOrdersCommandHandlerTests()
    {
        _userMock.Id.Returns("testuser");
        _handler = new UpdateCapitalOrdersCommandHandler(_repositoryMock, _unitOfWorkMock, _userMock);
    }

    [Fact]
    public async Task Handle_Should_UpdateOrderIndexes_And_SaveChanges()
    {
        // Arrange
        var command = new UpdateCapitalOrdersCommand(new List<CapitalOrder>
        {
            new(1, 0),
            new(2, 1),
        });

        // Act
        var result = await _handler.Handle(command, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();

        await _repositoryMock.Received(1)
            .UpdateOrderIndexesAsync(
                Arg.Is<IList<(int, int)>>(x => x.Any(c => c.Item2 == 0) && x.Any(c => c.Item2 == 1)),
                Arg.Any<string>(),
                Arg.Any<CancellationToken>());

        await _unitOfWorkMock.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }
}
