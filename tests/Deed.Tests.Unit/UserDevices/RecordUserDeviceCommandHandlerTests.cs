using Deed.Application.Abstractions.Services;
using Deed.Application.Auth;
using Deed.Application.UserDevices;
using Deed.Application.UserDevices.Commands.Record;
using Deed.Domain.Entities;
using Deed.Domain.Providers;
using Deed.Domain.Repositories;
using FluentAssertions;
using NSubstitute;
using NSubstitute.ExceptionExtensions;
using UserSettingsEntity = Deed.Domain.Entities.UserSettings;

namespace Deed.Tests.Unit.UserDevices;

public sealed class RecordUserDeviceCommandHandlerTests
{
    private const string ChromeOnWindows = "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/120.0.0.0 Safari/537.36";

    private static readonly DateTimeOffset Now = new(2026, 11, 29, 12, 0, 0, TimeSpan.Zero);

    private readonly IUser _userMock = Substitute.For<IUser>();
    private readonly IUserDeviceRepository _repositoryMock = Substitute.For<IUserDeviceRepository>();
    private readonly IUserSettingsRepository _settingsRepositoryMock = Substitute.For<IUserSettingsRepository>();
    private readonly IEmailService _emailServiceMock = Substitute.For<IEmailService>();
    private readonly IUnitOfWork _unitOfWorkMock = Substitute.For<IUnitOfWork>();
    private readonly IDateTimeProvider _dateTimeProviderMock = Substitute.For<IDateTimeProvider>();

    private readonly RecordUserDeviceCommandHandler _handler;

    public RecordUserDeviceCommandHandlerTests()
    {
        _userMock.Id.Returns("auth0|owner");
        _userMock.IsAuthenticated.Returns(true);
        _dateTimeProviderMock.UtcNow.Returns(Now);
        _repositoryMock.GetAsync(Arg.Any<ISpecification<UserDevice>>(), Arg.Any<CancellationToken>()).Returns((UserDevice?)null);

        _handler = new RecordUserDeviceCommandHandler(
            _userMock,
            _repositoryMock,
            _settingsRepositoryMock,
            _emailServiceMock,
            _unitOfWorkMock,
            _dateTimeProviderMock);
    }

    [Fact]
    public async Task Handle_AnonymousUser_RecordsNothing()
    {
        // Arrange
        _userMock.IsAuthenticated.Returns(false);
        _userMock.Id.Returns("System");

        // Act
        var result = await _handler.Handle(new RecordUserDeviceCommand("device-1", ChromeOnWindows, "203.0.113.57"), CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        await _repositoryMock.DidNotReceive().GetAsync(Arg.Any<ISpecification<UserDevice>>(), Arg.Any<CancellationToken>());
        _repositoryMock.DidNotReceive().Create(Arg.Any<UserDevice>());
        await _unitOfWorkMock.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public async Task Handle_BlankDeviceId_RecordsNothing(string deviceId)
    {
        // Arrange

        // Act
        var result = await _handler.Handle(new RecordUserDeviceCommand(deviceId, ChromeOnWindows, "203.0.113.57"), CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        _repositoryMock.DidNotReceive().Create(Arg.Any<UserDevice>());
        await _unitOfWorkMock.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_FirstDeviceOfUser_IsAcknowledgedAndNoEmailIsSent()
    {
        // Arrange
        _repositoryMock.AnyAsync(Arg.Any<ISpecification<UserDevice>>(), Arg.Any<CancellationToken>()).Returns(false);

        // Act
        var result = await _handler.Handle(new RecordUserDeviceCommand("device-1", ChromeOnWindows, "203.0.113.57"), CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        _repositoryMock.Received(1).Create(Arg.Is<UserDevice>(d =>
            d.IsAcknowledged
            && d.CreatedBy == "auth0|owner"
            && d.DeviceKey == UserDeviceKey.Hash("device-1")
            && d.Label == "Chrome 120 on Windows"
            && d.UserAgent == ChromeOnWindows
            && d.IpAddress == "203.0.113.x"
            && d.FirstSeenAt == Now
            && d.LastSeenAt == Now));
        await _unitOfWorkMock.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
        await _emailServiceMock.DidNotReceive().SendAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_LaterDevice_IsStoredAsNewAndNeverKeepsTheRawDeviceId()
    {
        // Arrange
        _repositoryMock.AnyAsync(Arg.Any<ISpecification<UserDevice>>(), Arg.Any<CancellationToken>()).Returns(true);

        // Act
        var result = await _handler.Handle(new RecordUserDeviceCommand("device-2", ChromeOnWindows, "203.0.113.57"), CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        _repositoryMock.Received(1).Create(Arg.Is<UserDevice>(d =>
            !d.IsAcknowledged
            && d.DeviceKey == UserDeviceKey.Hash("device-2")
            && d.DeviceKey != "device-2"
            && d.DeviceKey.Length == 64));
        await _unitOfWorkMock.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_LongUserAgent_IsTruncatedToTheColumnLength()
    {
        // Arrange
        var userAgent = ChromeOnWindows + new string('x', 1000);

        // Act
        await _handler.Handle(new RecordUserDeviceCommand("device-1", userAgent, null), CancellationToken.None);

        // Assert
        _repositoryMock.Received(1).Create(Arg.Is<UserDevice>(d => d.UserAgent.Length == 512 && d.IpAddress == null));
    }

    [Fact]
    public async Task Handle_LaterDeviceWithEmailEnabled_SendsOneEmail()
    {
        // Arrange
        _repositoryMock.AnyAsync(Arg.Any<ISpecification<UserDevice>>(), Arg.Any<CancellationToken>()).Returns(true);
        _settingsRepositoryMock.GetAsync("auth0|owner", Arg.Any<CancellationToken>())
            .Returns(new UserSettingsEntity { EmailNotificationsEnabled = true, Email = "owner@example.com", TimeZoneId = "UTC" });

        // Act
        var result = await _handler.Handle(new RecordUserDeviceCommand("device-2", ChromeOnWindows, "203.0.113.57"), CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        await _emailServiceMock.Received(1).SendAsync(
            "owner@example.com",
            Arg.Any<string>(),
            Arg.Is<string>(body => body.Contains("Chrome 120 on Windows") && body.Contains("203.0.113.x") && body.Contains("29 Nov 2026, 12:00")),
            Arg.Any<CancellationToken>());
    }

    [Theory]
    [InlineData(false, "owner@example.com")]
    [InlineData(true, null)]
    [InlineData(true, "  ")]
    public async Task Handle_LaterDeviceWithEmailDisabledOrMissing_SendsNoEmail(
        bool enabled,
        string? email)
    {
        // Arrange
        _repositoryMock.AnyAsync(Arg.Any<ISpecification<UserDevice>>(), Arg.Any<CancellationToken>()).Returns(true);
        _settingsRepositoryMock.GetAsync("auth0|owner", Arg.Any<CancellationToken>())
            .Returns(new UserSettingsEntity { EmailNotificationsEnabled = enabled, Email = email });

        // Act
        var result = await _handler.Handle(new RecordUserDeviceCommand("device-2", ChromeOnWindows, "203.0.113.57"), CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        await _emailServiceMock.DidNotReceive().SendAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_LaterDeviceWithoutSettings_SendsNoEmail()
    {
        // Arrange
        _repositoryMock.AnyAsync(Arg.Any<ISpecification<UserDevice>>(), Arg.Any<CancellationToken>()).Returns(true);
        _settingsRepositoryMock.GetAsync("auth0|owner", Arg.Any<CancellationToken>()).Returns((UserSettingsEntity?)null);

        // Act
        var result = await _handler.Handle(new RecordUserDeviceCommand("device-2", ChromeOnWindows, "203.0.113.57"), CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        await _emailServiceMock.DidNotReceive().SendAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_EmailFails_StillSucceeds()
    {
        // Arrange
        _repositoryMock.AnyAsync(Arg.Any<ISpecification<UserDevice>>(), Arg.Any<CancellationToken>()).Returns(true);
        _settingsRepositoryMock.GetAsync("auth0|owner", Arg.Any<CancellationToken>())
            .Returns(new UserSettingsEntity { EmailNotificationsEnabled = true, Email = "owner@example.com" });
        _emailServiceMock.SendAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .ThrowsAsync(new InvalidOperationException("smtp down"));

        // Act
        var result = await _handler.Handle(new RecordUserDeviceCommand("device-2", ChromeOnWindows, "203.0.113.57"), CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        await _unitOfWorkMock.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_KnownDeviceSeenRecently_DoesNotWrite()
    {
        // Arrange
        var lastSeen = Now.AddMinutes(-9);
        var existing = new UserDevice { DeviceKey = UserDeviceKey.Hash("device-1"), LastSeenAt = lastSeen, IsAcknowledged = true };
        _repositoryMock.GetAsync(Arg.Any<ISpecification<UserDevice>>(), Arg.Any<CancellationToken>()).Returns(existing);

        // Act
        var result = await _handler.Handle(new RecordUserDeviceCommand("device-1", ChromeOnWindows, "203.0.113.57"), CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        existing.LastSeenAt.Should().Be(lastSeen);
        _repositoryMock.DidNotReceive().Create(Arg.Any<UserDevice>());
        await _unitOfWorkMock.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_KnownDeviceSeenLongAgo_UpdatesLastSeenAndKeepsAcknowledgement()
    {
        // Arrange
        var existing = new UserDevice
        {
            DeviceKey = UserDeviceKey.Hash("device-1"),
            LastSeenAt = Now.AddMinutes(-11),
            FirstSeenAt = Now.AddDays(-5),
            IsAcknowledged = false,
            IpAddress = "198.51.100.x"
        };
        _repositoryMock.GetAsync(Arg.Any<ISpecification<UserDevice>>(), Arg.Any<CancellationToken>()).Returns(existing);

        // Act
        var result = await _handler.Handle(new RecordUserDeviceCommand("device-1", ChromeOnWindows, "203.0.113.57"), CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        existing.LastSeenAt.Should().Be(Now);
        existing.FirstSeenAt.Should().Be(Now.AddDays(-5));
        existing.IsAcknowledged.Should().BeFalse();
        existing.IpAddress.Should().Be("203.0.113.x");
        existing.Label.Should().Be("Chrome 120 on Windows");
        _repositoryMock.DidNotReceive().Create(Arg.Any<UserDevice>());
        await _unitOfWorkMock.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
        await _emailServiceMock.DidNotReceive().SendAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>());
    }
}
