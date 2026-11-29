using Deed.Application.Auth;
using Deed.Application.UserDevices.Commands.Acknowledge;
using Deed.Application.UserDevices.Specifications;
using Deed.Domain.Entities;
using Deed.Domain.Repositories;
using FluentAssertions;
using NSubstitute;

namespace Deed.Tests.Unit.UserDevices;

public sealed class AcknowledgeUserDevicesCommandHandlerTests
{
    private readonly IUser _userMock = Substitute.For<IUser>();
    private readonly IUserDeviceRepository _repositoryMock = Substitute.For<IUserDeviceRepository>();
    private readonly IUnitOfWork _unitOfWorkMock = Substitute.For<IUnitOfWork>();

    private readonly AcknowledgeUserDevicesCommandHandler _handler;

    public AcknowledgeUserDevicesCommandHandlerTests()
    {
        _userMock.Id.Returns("auth0|owner");

        _handler = new AcknowledgeUserDevicesCommandHandler(_userMock, _repositoryMock, _unitOfWorkMock);
    }

    [Fact]
    public async Task Handle_NewDevices_AcknowledgesAllAndSaves()
    {
        // Arrange
        UserDevice[] devices =
        [
            new(1) { DeviceKey = "a", IsAcknowledged = false },
            new(2) { DeviceKey = "b", IsAcknowledged = false }
        ];
        _repositoryMock.GetAllAsync(Arg.Any<NewUserDevicesSpecification>(), Arg.Any<CancellationToken>()).Returns(devices);

        // Act
        var result = await _handler.Handle(new AcknowledgeUserDevicesCommand(), CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        devices.Should().OnlyContain(d => d.IsAcknowledged);
        await _unitOfWorkMock.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_NothingNew_DoesNotSave()
    {
        // Arrange
        _repositoryMock.GetAllAsync(Arg.Any<NewUserDevicesSpecification>(), Arg.Any<CancellationToken>()).Returns([]);

        // Act
        var result = await _handler.Handle(new AcknowledgeUserDevicesCommand(), CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        await _unitOfWorkMock.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }
}
