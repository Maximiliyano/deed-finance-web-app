using Deed.Infrastructure.BackgroundJobs.StatementMailSync;
using FluentAssertions;
using Microsoft.Extensions.DependencyInjection;
using NSubstitute;
using Quartz;

namespace Deed.Tests.Unit.BackgroundJobs;

public sealed class QuartzStatementMailSyncTriggerTests
{
    [Fact]
    public async Task TriggerAsync_SchedulerAvailable_FiresTheMailJobWithTheKeys()
    {
        // Arrange
        var scheduler = Substitute.For<IScheduler>();
        var factory = Substitute.For<ISchedulerFactory>();
        factory.GetScheduler(Arg.Any<CancellationToken>()).Returns(scheduler);
        var trigger = new QuartzStatementMailSyncTrigger(new ServiceCollection().AddSingleton(factory).BuildServiceProvider());

        // Act
        await trigger.TriggerAsync(["KEY1", "KEY2"], CancellationToken.None);

        // Assert
        await scheduler.Received(1).TriggerJob(
            Arg.Is<JobKey>(key => key.Name == nameof(StatementMailSyncJob)),
            Arg.Is<JobDataMap>(data => data.GetString(StatementMailSyncJob.KeysKey) == "KEY1,KEY2"),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task TriggerAsync_NoKeys_DoesNothing()
    {
        // Arrange
        var scheduler = Substitute.For<IScheduler>();
        var factory = Substitute.For<ISchedulerFactory>();
        factory.GetScheduler(Arg.Any<CancellationToken>()).Returns(scheduler);
        var trigger = new QuartzStatementMailSyncTrigger(new ServiceCollection().AddSingleton(factory).BuildServiceProvider());

        // Act
        await trigger.TriggerAsync([], CancellationToken.None);

        // Assert
        await scheduler.DidNotReceive().TriggerJob(Arg.Any<JobKey>(), Arg.Any<JobDataMap>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task TriggerAsync_NoScheduler_DoesNothing()
    {
        // Arrange
        var trigger = new QuartzStatementMailSyncTrigger(new ServiceCollection().BuildServiceProvider());

        // Act
        var act = () => trigger.TriggerAsync(["KEY1"], CancellationToken.None);

        // Assert
        await act.Should().NotThrowAsync();
    }

    [Fact]
    public async Task TriggerAsync_SchedulerFails_IsSwallowed()
    {
        // Arrange
        var scheduler = Substitute.For<IScheduler>();
        scheduler
            .TriggerJob(Arg.Any<JobKey>(), Arg.Any<JobDataMap>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromException(new InvalidOperationException("down")));
        var factory = Substitute.For<ISchedulerFactory>();
        factory.GetScheduler(Arg.Any<CancellationToken>()).Returns(scheduler);
        var trigger = new QuartzStatementMailSyncTrigger(new ServiceCollection().AddSingleton(factory).BuildServiceProvider());

        // Act
        var act = () => trigger.TriggerAsync(["KEY1"], CancellationToken.None);

        // Assert
        await act.Should().NotThrowAsync();
    }
}
