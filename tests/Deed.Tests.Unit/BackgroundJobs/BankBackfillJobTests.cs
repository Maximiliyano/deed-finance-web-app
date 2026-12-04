using Deed.Application.BankConnections.Service;
using Deed.Infrastructure.BackgroundJobs.BankBackfill;
using FluentAssertions;
using NSubstitute;
using Quartz;

namespace Deed.Tests.Unit.BackgroundJobs;

public sealed class BankBackfillJobTests
{
    private readonly IBankBackfillService _service = Substitute.For<IBankBackfillService>();
    private readonly IScheduler _scheduler = Substitute.For<IScheduler>();
    private readonly IJobExecutionContext _context = Substitute.For<IJobExecutionContext>();
    private readonly JobKey _jobKey = JobKey.Create(nameof(BankBackfillJob));

    public BankBackfillJobTests()
    {
        var detail = Substitute.For<IJobDetail>();
        detail.Key.Returns(_jobKey);
        _context.JobDetail.Returns(detail);
        _context.Scheduler.Returns(_scheduler);
    }

    [Fact]
    public async Task Execute_NothingLeftToImport_RunsOnceAndDoesNotScheduleAnotherRun()
    {
        // Arrange
        _service.HasPendingBackfillAsync(Arg.Any<CancellationToken>()).Returns(false);
        var job = new BankBackfillJob(_service);

        // Act
        await job.Execute(_context);

        // Assert
        await _service.Received(1).BackfillAsync(Arg.Any<CancellationToken>());
        await _scheduler.DidNotReceive().ScheduleJob(Arg.Any<ITrigger>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Execute_HistoryStillPending_SchedulesTheNextRunAboutAMinuteLater()
    {
        // Arrange
        _service.HasPendingBackfillAsync(Arg.Any<CancellationToken>()).Returns(true);
        var job = new BankBackfillJob(_service);
        var before = DateTimeOffset.UtcNow;

        // Act
        await job.Execute(_context);

        // Assert
        await _scheduler.Received(1).ScheduleJob(
            Arg.Is<ITrigger>(t =>
                t.JobKey.Equals(_jobKey)
                && t.StartTimeUtc >= before.Add(BankBackfillJob.NextRunDelay).AddSeconds(-1)
                && t.StartTimeUtc <= DateTimeOffset.UtcNow.Add(BankBackfillJob.NextRunDelay).AddSeconds(1)),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public void NextRunDelay_RespectsMonobankOneRequestPerMinuteLimit()
    {
        // Assert
        BankBackfillJob.NextRunDelay.Should().BeGreaterThanOrEqualTo(TimeSpan.FromMinutes(1));
    }
}
