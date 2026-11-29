using Deed.Application.Auth;
using Deed.Application.UserDevices;
using Deed.Application.UserDevices.Commands.Remove;
using Deed.Application.UserDevices.Specifications;
using Deed.Domain.Entities;
using Deed.Domain.Errors;
using Deed.Domain.Repositories;
using FluentAssertions;
using NSubstitute;

namespace Deed.Tests.Unit.UserDevices;

public sealed class RemoveUserDeviceCommandHandlerTests
{
    private readonly IUser _userMock = Substitute.For<IUser>();
    private readonly IUserDeviceRepository _repositoryMock = Substitute.For<IUserDeviceRepository>();
    private readonly IUnitOfWork _unitOfWorkMock = Substitute.For<IUnitOfWork>();

    private readonly RemoveUserDeviceCommandHandler _handler;

    public RemoveUserDeviceCommandHandlerTests()
    {
        _userMock.Id.Returns("auth0|owner");

        _handler = new RemoveUserDeviceCommandHandler(_userMock, _repositoryMock, _unitOfWorkMock);
    }

    [Fact]
    public async Task Handle_OtherDevice_DeletesItAndSaves()
    {
        // Arrange
        var device = new UserDevice(5) { DeviceKey = UserDeviceKey.Hash("device-2") };
        _repositoryMock.GetAsync(Arg.Any<UserDeviceByIdSpecification>(), Arg.Any<CancellationToken>()).Returns(device);

        // Act
        var result = await _handler.Handle(new RemoveUserDeviceCommand(5, "device-1"), CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        _repositoryMock.Received(1).Delete(device);
        await _unitOfWorkMock.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_CurrentDevice_ReturnsCurrentDeviceErrorAndKeepsIt()
    {
        // Arrange
        var device = new UserDevice(5) { DeviceKey = UserDeviceKey.Hash("device-1") };
        _repositoryMock.GetAsync(Arg.Any<UserDeviceByIdSpecification>(), Arg.Any<CancellationToken>()).Returns(device);

        // Act
        var result = await _handler.Handle(new RemoveUserDeviceCommand(5, "device-1"), CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.Errors.Should().Contain(DomainErrors.UserDevice.CurrentDevice);
        _repositoryMock.DidNotReceive().Delete(Arg.Any<UserDevice>());
        await _unitOfWorkMock.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_NoCookie_AllowsRemovingAnyOwnDevice()
    {
        // Arrange
        var device = new UserDevice(5) { DeviceKey = UserDeviceKey.Hash("device-1") };
        _repositoryMock.GetAsync(Arg.Any<UserDeviceByIdSpecification>(), Arg.Any<CancellationToken>()).Returns(device);

        // Act
        var result = await _handler.Handle(new RemoveUserDeviceCommand(5, null), CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        _repositoryMock.Received(1).Delete(device);
    }

    [Fact]
    public async Task Handle_UnknownOrForeignDevice_ReturnsNotFound()
    {
        // Arrange
        _repositoryMock.GetAsync(Arg.Any<UserDeviceByIdSpecification>(), Arg.Any<CancellationToken>()).Returns((UserDevice?)null);

        // Act
        var result = await _handler.Handle(new RemoveUserDeviceCommand(99, "device-1"), CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.Errors.Should().Contain(DomainErrors.UserDevice.NotFound);
        _repositoryMock.DidNotReceive().Delete(Arg.Any<UserDevice>());
        await _unitOfWorkMock.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public void Specification_ScopesTheLookupToTheOwnerAndTheId()
    {
        // Arrange
        var spec = new UserDeviceByIdSpecification(5, "auth0|owner");
        var predicate = spec.Criteria!.Compile();

        // Act
        var own = predicate(new UserDevice(5) { DeviceKey = "a", CreatedBy = "auth0|owner" });
        var foreign = predicate(new UserDevice(5) { DeviceKey = "a", CreatedBy = "auth0|someone-else" });
        var otherId = predicate(new UserDevice(6) { DeviceKey = "a", CreatedBy = "auth0|owner" });

        // Assert
        own.Should().BeTrue();
        foreign.Should().BeFalse();
        otherId.Should().BeFalse();
        spec.Tracking.Should().BeTrue();
    }
}
