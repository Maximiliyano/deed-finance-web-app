using Deed.Application.Reminders;
using Deed.Domain.Repositories;
using Deed.Infrastructure.BackgroundJobs.ReminderDigest;
using NSubstitute;
using Quartz;
using UserSettingsEntity = Deed.Domain.Entities.UserSettings;

namespace Deed.Tests.Unit.BackgroundJobs;

public sealed class ReminderDigestJobTests
{
    private readonly IUserSettingsRepository _settings = Substitute.For<IUserSettingsRepository>();
    private readonly IReminderDigestService _digest = Substitute.For<IReminderDigestService>();
    private readonly IJobExecutionContext _context = Substitute.For<IJobExecutionContext>();

    [Fact]
    public async Task Execute_UtilityBillCronFiredRecently_RequestsUtilityBills()
    {
        // Arrange
        _settings.GetAllWithRemindersEnabledAsync(Arg.Any<CancellationToken>()).Returns([Settings("0 0/5 * * * ?", enabled: true)]);

        // Act
        await new ReminderDigestJob(_settings, _digest).Execute(_context);

        // Assert
        await _digest.Received(1).SendAsync(
            Arg.Any<UserSettingsEntity>(),
            Arg.Is<ReminderDigestRequest>(r => r.IncludeUtilityBills && !r.IncludeBalance && !r.IncludeDebts && r.ActivitySince == null),
            Arg.Any<DateTimeOffset>(),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Execute_UtilityBillReminderDisabled_DoesNotSend()
    {
        // Arrange
        _settings.GetAllWithRemindersEnabledAsync(Arg.Any<CancellationToken>()).Returns([Settings("0 0/5 * * * ?", enabled: false)]);

        // Act
        await new ReminderDigestJob(_settings, _digest).Execute(_context);

        // Assert
        await _digest.DidNotReceive().SendAsync(Arg.Any<UserSettingsEntity>(), Arg.Any<ReminderDigestRequest>(), Arg.Any<DateTimeOffset>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Execute_UtilityBillCronNotInWindow_DoesNotSend()
    {
        // Arrange
        var farAway = DateTimeOffset.UtcNow.AddHours(6);
        var cron = $"0 {farAway.Minute} {farAway.Hour} * * ?";
        _settings.GetAllWithRemindersEnabledAsync(Arg.Any<CancellationToken>()).Returns([Settings(cron, enabled: true)]);

        // Act
        await new ReminderDigestJob(_settings, _digest).Execute(_context);

        // Assert
        await _digest.DidNotReceive().SendAsync(Arg.Any<UserSettingsEntity>(), Arg.Any<ReminderDigestRequest>(), Arg.Any<DateTimeOffset>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Execute_UtilityBillReminderWithSummaryEmailOff_DoesNotSend()
    {
        // Arrange
        _settings.GetAllWithRemindersEnabledAsync(Arg.Any<CancellationToken>()).Returns([Settings("0 0/5 * * * ?", enabled: true, summary: false)]);

        // Act
        await new ReminderDigestJob(_settings, _digest).Execute(_context);

        // Assert
        await _digest.DidNotReceive().SendAsync(Arg.Any<UserSettingsEntity>(), Arg.Any<ReminderDigestRequest>(), Arg.Any<DateTimeOffset>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Execute_UtilityBillsAndBalanceOnSameSchedule_AreRequestedTogether()
    {
        // Arrange
        var settings = Settings("0 0/5 * * * ?", enabled: true);
        settings.BalanceReminderEnabled = true;
        settings.BalanceReminderCron = "0 0/5 * * * ?";
        _settings.GetAllWithRemindersEnabledAsync(Arg.Any<CancellationToken>()).Returns([settings]);

        // Act
        await new ReminderDigestJob(_settings, _digest).Execute(_context);

        // Assert
        await _digest.Received(1).SendAsync(
            Arg.Any<UserSettingsEntity>(),
            Arg.Is<ReminderDigestRequest>(r => r.IncludeUtilityBills && r.IncludeBalance),
            Arg.Any<DateTimeOffset>(),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Execute_SummarySectionsWithSummaryEmailOff_AreNotSent()
    {
        // Arrange
        var settings = Settings("0 0/5 * * * ?", enabled: false, summary: false);
        settings.BalanceReminderEnabled = true;
        settings.BalanceReminderCron = "0 0/5 * * * ?";
        _settings.GetAllWithRemindersEnabledAsync(Arg.Any<CancellationToken>()).Returns([settings]);

        // Act
        await new ReminderDigestJob(_settings, _digest).Execute(_context);

        // Assert
        await _digest.DidNotReceive().SendAsync(Arg.Any<UserSettingsEntity>(), Arg.Any<ReminderDigestRequest>(), Arg.Any<DateTimeOffset>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Execute_CronFiredBetweenPreviousAndScheduledTick_Sends()
    {
        // Arrange
        var scheduled = new DateTimeOffset(2026, 12, 2, 21, 31, 0, TimeSpan.Zero);
        _context.ScheduledFireTimeUtc.Returns(scheduled);
        _context.PreviousFireTimeUtc.Returns(scheduled.AddMinutes(-1));
        _settings.GetAllWithRemindersEnabledAsync(Arg.Any<CancellationToken>()).Returns([Settings("0 31 21 * * ?", enabled: true)]);

        // Act
        await new ReminderDigestJob(_settings, _digest).Execute(_context);

        // Assert
        await _digest.Received(1).SendAsync(
            Arg.Any<UserSettingsEntity>(),
            Arg.Is<ReminderDigestRequest>(r => r.IncludeUtilityBills),
            Arg.Any<DateTimeOffset>(),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Execute_CronFiredAtPreviousTick_DoesNotSendAgain()
    {
        // Arrange
        var scheduled = new DateTimeOffset(2026, 12, 2, 21, 32, 0, TimeSpan.Zero);
        _context.ScheduledFireTimeUtc.Returns(scheduled);
        _context.PreviousFireTimeUtc.Returns(scheduled.AddMinutes(-1));
        _settings.GetAllWithRemindersEnabledAsync(Arg.Any<CancellationToken>()).Returns([Settings("0 31 21 * * ?", enabled: true)]);

        // Act
        await new ReminderDigestJob(_settings, _digest).Execute(_context);

        // Assert
        await _digest.DidNotReceive().SendAsync(Arg.Any<UserSettingsEntity>(), Arg.Any<ReminderDigestRequest>(), Arg.Any<DateTimeOffset>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Execute_CronFiresAfterScheduledTick_DoesNotSend()
    {
        // Arrange
        var scheduled = new DateTimeOffset(2026, 12, 2, 21, 30, 0, TimeSpan.Zero);
        _context.ScheduledFireTimeUtc.Returns(scheduled);
        _context.PreviousFireTimeUtc.Returns(scheduled.AddMinutes(-1));
        _settings.GetAllWithRemindersEnabledAsync(Arg.Any<CancellationToken>()).Returns([Settings("0 31 21 * * ?", enabled: true)]);

        // Act
        await new ReminderDigestJob(_settings, _digest).Execute(_context);

        // Assert
        await _digest.DidNotReceive().SendAsync(Arg.Any<UserSettingsEntity>(), Arg.Any<ReminderDigestRequest>(), Arg.Any<DateTimeOffset>(), Arg.Any<CancellationToken>());
    }

    private static UserSettingsEntity Settings(
        string cron,
        bool enabled,
        bool summary = true)
        => new()
        {
            Email = "user@test.com",
            EmailNotificationsEnabled = summary,
            UtilityBillReminderEnabled = enabled,
            UtilityBillReminderCron = cron
        };
}
