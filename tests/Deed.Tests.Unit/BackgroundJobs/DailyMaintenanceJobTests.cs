using Deed.Application.BankConnections.Service;
using Deed.Application.BudgetEstimations.Recurring;
using Deed.Application.DeletedItems;
using Deed.Infrastructure.BackgroundJobs.DailyMaintenance;
using FluentAssertions;
using NSubstitute;
using NSubstitute.ExceptionExtensions;
using Quartz;

namespace Deed.Tests.Unit.BackgroundJobs;

public sealed class DailyMaintenanceJobTests
{
    private readonly ISoftDeletePurgeService _purge = Substitute.For<ISoftDeletePurgeService>();
    private readonly IBankAccountRefreshService _refresh = Substitute.For<IBankAccountRefreshService>();
    private readonly IRecurringBudgetEstimationService _estimations = Substitute.For<IRecurringBudgetEstimationService>();
    private readonly IJobExecutionContext _context = Substitute.For<IJobExecutionContext>();
    private readonly DailyMaintenanceJob _job;

    public DailyMaintenanceJobTests()
    {
        _job = new DailyMaintenanceJob(_purge, _refresh, _estimations);
    }

    [Fact]
    public async Task Execute_RunsEveryStepOnce()
    {
        // Act
        await _job.Execute(_context);

        // Assert
        await _purge.Received(1).PurgeAsync(Arg.Any<CancellationToken>());
        await _refresh.Received(1).RefreshAsync(Arg.Any<CancellationToken>());
        await _estimations.Received(1).CreateDueAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Execute_FirstStepFails_StillRunsTheRestAndDoesNotThrow()
    {
        // Arrange
        _purge.PurgeAsync(Arg.Any<CancellationToken>()).ThrowsAsync(new InvalidOperationException("db down"));

        // Act
        var act = () => _job.Execute(_context);

        // Assert
        await act.Should().NotThrowAsync();
        await _refresh.Received(1).RefreshAsync(Arg.Any<CancellationToken>());
        await _estimations.Received(1).CreateDueAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Execute_MiddleStepFails_StillRunsTheLastOne()
    {
        // Arrange
        _refresh.RefreshAsync(Arg.Any<CancellationToken>()).ThrowsAsync(new HttpRequestException("bank down"));

        // Act
        await _job.Execute(_context);

        // Assert
        await _purge.Received(1).PurgeAsync(Arg.Any<CancellationToken>());
        await _estimations.Received(1).CreateDueAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Execute_Cancelled_PropagatesTheCancellation()
    {
        // Arrange
        _purge.PurgeAsync(Arg.Any<CancellationToken>()).ThrowsAsync(new OperationCanceledException());

        // Act
        var act = () => _job.Execute(_context);

        // Assert
        await act.Should().ThrowAsync<OperationCanceledException>();
        await _refresh.DidNotReceive().RefreshAsync(Arg.Any<CancellationToken>());
    }
}
