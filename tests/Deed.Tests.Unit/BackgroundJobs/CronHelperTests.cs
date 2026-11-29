using Deed.Infrastructure.BackgroundJobs;
using FluentAssertions;

namespace Deed.Tests.Unit.BackgroundJobs;

public sealed class CronHelperTests
{
    private const string NinePmDaily = "0 0 21 * * ?";
    private static readonly TimeZoneInfo Kyiv = TimeZoneInfo.FindSystemTimeZoneById("Europe/Kyiv");

    [Fact]
    public void HasFiredInWindow_NoZone_UsesUtc()
    {
        // Arrange
        var end = new DateTimeOffset(2026, 11, 28, 21, 5, 0, TimeSpan.Zero);

        // Act
        var fired = CronHelper.HasFiredInWindow(NinePmDaily, end.AddMinutes(-15), end);

        // Assert
        fired.Should().BeTrue();
    }

    [Fact]
    public void HasFiredInWindow_UserZone_FiresAtLocalTime()
    {
        // Arrange
        var end = new DateTimeOffset(2026, 11, 28, 19, 5, 0, TimeSpan.Zero);

        // Act
        var inKyiv = CronHelper.HasFiredInWindow(NinePmDaily, end.AddMinutes(-15), end, Kyiv);
        var inUtc = CronHelper.HasFiredInWindow(NinePmDaily, end.AddMinutes(-15), end);

        // Assert
        inKyiv.Should().BeTrue();
        inUtc.Should().BeFalse();
    }

    [Fact]
    public void HasFiredInWindow_UserZoneInSummer_FollowsDaylightSaving()
    {
        // Arrange
        var end = new DateTimeOffset(2026, 7, 15, 18, 5, 0, TimeSpan.Zero);

        // Act
        var fired = CronHelper.HasFiredInWindow(NinePmDaily, end.AddMinutes(-15), end, Kyiv);

        // Assert
        fired.Should().BeTrue();
    }

    [Fact]
    public void HasFiredInWindow_UserZone_DoesNotFireAtUtcNinePm()
    {
        // Arrange
        var end = new DateTimeOffset(2026, 11, 28, 21, 5, 0, TimeSpan.Zero);

        // Act
        var fired = CronHelper.HasFiredInWindow(NinePmDaily, end.AddMinutes(-15), end, Kyiv);

        // Assert
        fired.Should().BeFalse();
    }
}
