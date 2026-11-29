using Deed.Application.Auth;
using Deed.Application.UserDevices;
using Deed.Application.UserDevices.Queries.GetAll;
using Deed.Application.UserDevices.Specifications;
using Deed.Domain.Entities;
using Deed.Domain.Repositories;
using FluentAssertions;
using NSubstitute;

namespace Deed.Tests.Unit.UserDevices;

public sealed class GetUserDevicesQueryHandlerTests
{
    private static readonly DateTimeOffset Now = new(2026, 11, 29, 12, 0, 0, TimeSpan.Zero);

    private readonly IUser _userMock = Substitute.For<IUser>();
    private readonly IUserDeviceRepository _repositoryMock = Substitute.For<IUserDeviceRepository>();

    private readonly GetUserDevicesQueryHandler _handler;

    public GetUserDevicesQueryHandlerTests()
    {
        _userMock.Id.Returns("auth0|owner");

        _handler = new GetUserDevicesQueryHandler(_userMock, _repositoryMock);
    }

    [Fact]
    public async Task Handle_CurrentCookie_MarksOnlyTheMatchingDeviceAsCurrent()
    {
        // Arrange
        UserDevice[] devices =
        [
            new(1) { DeviceKey = UserDeviceKey.Hash("device-1"), Label = "Chrome on Windows", IpAddress = "203.0.113.x", FirstSeenAt = Now.AddDays(-3), LastSeenAt = Now, IsAcknowledged = true },
            new(2) { DeviceKey = UserDeviceKey.Hash("device-2"), Label = "Safari on iOS", IpAddress = null, FirstSeenAt = Now.AddHours(-1), LastSeenAt = Now.AddMinutes(-30), IsAcknowledged = false }
        ];
        _repositoryMock.GetAllAsync(Arg.Any<UserDevicesByUserSpecification>(), Arg.Any<CancellationToken>()).Returns(devices);

        // Act
        var result = await _handler.Handle(new GetUserDevicesQuery("device-1"), CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Value.Should().HaveCount(2);
        result.Value![0].Id.Should().Be(1);
        result.Value[0].IsCurrent.Should().BeTrue();
        result.Value[0].IsNew.Should().BeFalse();
        result.Value[0].Label.Should().Be("Chrome on Windows");
        result.Value[0].IpAddress.Should().Be("203.0.113.x");
        result.Value[1].IsCurrent.Should().BeFalse();
        result.Value[1].IsNew.Should().BeTrue();
        result.Value[1].IpAddress.Should().BeNull();
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    public async Task Handle_NoCookie_MarksNoDeviceAsCurrent(string? cookie)
    {
        // Arrange
        UserDevice[] devices = [new(1) { DeviceKey = UserDeviceKey.Hash("device-1"), IsAcknowledged = true }];
        _repositoryMock.GetAllAsync(Arg.Any<UserDevicesByUserSpecification>(), Arg.Any<CancellationToken>()).Returns(devices);

        // Act
        var result = await _handler.Handle(new GetUserDevicesQuery(cookie), CancellationToken.None);

        // Assert
        result.Value.Should().ContainSingle().Which.IsCurrent.Should().BeFalse();
    }

    [Fact]
    public async Task Handle_NoDevices_ReturnsEmptyList()
    {
        // Arrange
        _repositoryMock.GetAllAsync(Arg.Any<UserDevicesByUserSpecification>(), Arg.Any<CancellationToken>()).Returns([]);

        // Act
        var result = await _handler.Handle(new GetUserDevicesQuery("device-1"), CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Value.Should().BeEmpty();
    }
}
