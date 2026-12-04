using Deed.Infrastructure.BackgroundJobs.BankBackfill;
using FluentAssertions;
using Microsoft.Extensions.DependencyInjection;
using NSubstitute;
using Quartz;

namespace Deed.Tests.Unit.BackgroundJobs;

public sealed class QuartzBankBackfillTriggerTests
{
    private readonly IScheduler _scheduler = Substitute.For<IScheduler>();
    private readonly QuartzBankBackfillTrigger _trigger;

    public QuartzBankBackfillTriggerTests()
    {
        var factory = Substitute.For<ISchedulerFactory>();
        factory.GetScheduler(Arg.Any<CancellationToken>()).Returns(_scheduler);
        _scheduler
            .GetTriggersOfJob(Arg.Any<JobKey>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<IReadOnlyCollection<ITrigger>>([]));
        _scheduler
            .GetCurrentlyExecutingJobs(Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<IReadOnlyCollection<IJobExecutionContext>>([]));
        _trigger = new QuartzBankBackfillTrigger(new ServiceCollection().AddSingleton(factory).BuildServiceProvider());
    }

    [Fact]
    public async Task TriggerAsync_NothingQueuedOrRunning_FiresTheBackfillJob()
    {
        // Act
        await _trigger.TriggerAsync(CancellationToken.None);

        // Assert
        await _scheduler.Received(1).TriggerJob(Arg.Is<JobKey>(key => key.Name == nameof(BankBackfillJob)), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task TriggerAsync_NextRunAlreadyQueued_DoesNotStartASecondChain()
    {
        // Arrange
        _scheduler
            .GetTriggersOfJob(Arg.Any<JobKey>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<IReadOnlyCollection<ITrigger>>([Substitute.For<ITrigger>()]));

        // Act
        await _trigger.TriggerAsync(CancellationToken.None);

        // Assert
        await _scheduler.DidNotReceive().TriggerJob(Arg.Any<JobKey>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task TriggerAsync_JobIsRunningRightNow_DoesNotStartASecondChain()
    {
        // Arrange
        var detail = Substitute.For<IJobDetail>();
        detail.Key.Returns(JobKey.Create(nameof(BankBackfillJob)));
        var running = Substitute.For<IJobExecutionContext>();
        running.JobDetail.Returns(detail);
        _scheduler
            .GetCurrentlyExecutingJobs(Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<IReadOnlyCollection<IJobExecutionContext>>([running]));

        // Act
        await _trigger.TriggerAsync(CancellationToken.None);

        // Assert
        await _scheduler.DidNotReceive().TriggerJob(Arg.Any<JobKey>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task TriggerAsync_AnotherJobIsRunning_StillFiresTheBackfillJob()
    {
        // Arrange
        var detail = Substitute.For<IJobDetail>();
        detail.Key.Returns(JobKey.Create("SomethingElse"));
        var running = Substitute.For<IJobExecutionContext>();
        running.JobDetail.Returns(detail);
        _scheduler
            .GetCurrentlyExecutingJobs(Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<IReadOnlyCollection<IJobExecutionContext>>([running]));

        // Act
        await _trigger.TriggerAsync(CancellationToken.None);

        // Assert
        await _scheduler.Received(1).TriggerJob(Arg.Any<JobKey>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task TriggerAsync_NoScheduler_DoesNothing()
    {
        // Arrange
        var trigger = new QuartzBankBackfillTrigger(new ServiceCollection().BuildServiceProvider());

        // Act
        var act = () => trigger.TriggerAsync(CancellationToken.None);

        // Assert
        await act.Should().NotThrowAsync();
    }

    [Fact]
    public async Task TriggerAsync_SchedulerFails_IsSwallowed()
    {
        // Arrange
        _scheduler.TriggerJob(Arg.Any<JobKey>(), Arg.Any<CancellationToken>()).Returns(Task.FromException(new InvalidOperationException("down")));

        // Act
        var act = () => _trigger.TriggerAsync(CancellationToken.None);

        // Assert
        await act.Should().NotThrowAsync();
    }
}
