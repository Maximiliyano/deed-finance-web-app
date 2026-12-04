using Deed.Application.BankConnections.Service;
using Deed.Infrastructure.BackgroundJobs.BankTransactionSync;
using NSubstitute;
using Quartz;

namespace Deed.Tests.Unit.BackgroundJobs;

public sealed class BankTransactionSyncJobTests
{
    private readonly IBankTransactionSyncService _service = Substitute.For<IBankTransactionSyncService>();
    private readonly IBankBackfillService _backfill = Substitute.For<IBankBackfillService>();
    private readonly IBankBackfillTrigger _trigger = Substitute.For<IBankBackfillTrigger>();
    private readonly IJobExecutionContext _context = Substitute.For<IJobExecutionContext>();

    [Fact]
    public async Task Execute_RunsTheServiceOnce()
    {
        // Arrange
        var job = new BankTransactionSyncJob(_service, _backfill, _trigger);

        // Act
        await job.Execute(_context);

        // Assert
        await _service.Received(1).SyncAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Execute_HistoryImportIsPending_StartsTheBackfillJob()
    {
        // Arrange
        _backfill.HasPendingBackfillAsync(Arg.Any<CancellationToken>()).Returns(true);
        var job = new BankTransactionSyncJob(_service, _backfill, _trigger);

        // Act
        await job.Execute(_context);

        // Assert
        await _trigger.Received(1).TriggerAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Execute_NoHistoryImportPending_LeavesTheBackfillJobAlone()
    {
        // Arrange
        _backfill.HasPendingBackfillAsync(Arg.Any<CancellationToken>()).Returns(false);
        var job = new BankTransactionSyncJob(_service, _backfill, _trigger);

        // Act
        await job.Execute(_context);

        // Assert
        await _trigger.DidNotReceive().TriggerAsync(Arg.Any<CancellationToken>());
    }
}
