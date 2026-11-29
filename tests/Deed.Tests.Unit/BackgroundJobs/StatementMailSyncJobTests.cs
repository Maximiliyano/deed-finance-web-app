using Deed.Application.Abstractions.Settings;
using Deed.Application.BankConnections.Statements;
using Deed.Infrastructure.BackgroundJobs.StatementMailSync;
using FluentAssertions;
using Microsoft.Extensions.Options;
using NSubstitute;
using Quartz;

namespace Deed.Tests.Unit.BackgroundJobs;

public sealed class StatementMailSyncJobTests
{
    private readonly IStatementMailSyncService _serviceMock = Substitute.For<IStatementMailSyncService>();
    private readonly IJobExecutionContext _contextMock = Substitute.For<IJobExecutionContext>();

    public StatementMailSyncJobTests()
    {
        _serviceMock
            .PollAsync(Arg.Any<IReadOnlySet<string>?>(), Arg.Any<CancellationToken>())
            .Returns(StatementMailPollResult.Empty);
        _contextMock.MergedJobDataMap.Returns(new JobDataMap());
    }

    [Fact]
    public async Task Execute_ScheduledRun_PollsEverythingWithoutAKeyFilter()
    {
        // Arrange
        var job = CreateJob(enabled: true);

        // Act
        await job.Execute(_contextMock);

        // Assert
        await _serviceMock.Received(1).PollAsync(null, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Execute_TriggeredWithKeys_PollsOnlyThoseKeys()
    {
        // Arrange
        var job = CreateJob(enabled: true);
        _contextMock.MergedJobDataMap.Returns(new JobDataMap { [StatementMailSyncJob.KeysKey] = "KEY1, KEY2" });

        // Act
        await job.Execute(_contextMock);

        // Assert
        await _serviceMock.Received(1).PollAsync(
            Arg.Is<IReadOnlySet<string>?>(keys => keys != null && keys.Count == 2 && keys.Contains("KEY1") && keys.Contains("KEY2")),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Execute_TriggeredWithBlankKeys_PollsNothingForOthers()
    {
        // Arrange
        var job = CreateJob(enabled: true);
        _contextMock.MergedJobDataMap.Returns(new JobDataMap { [StatementMailSyncJob.KeysKey] = " " });

        // Act
        await job.Execute(_contextMock);

        // Assert
        await _serviceMock.Received(1).PollAsync(Arg.Is<IReadOnlySet<string>?>(keys => keys != null && keys.Count == 0), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Execute_MailboxNotConfigured_DoesNotPoll()
    {
        // Arrange
        var job = CreateJob(enabled: false);

        // Act
        await job.Execute(_contextMock);

        // Assert
        await _serviceMock.DidNotReceive().PollAsync(Arg.Any<IReadOnlySet<string>?>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Execute_PollFails_IsSwallowed()
    {
        // Arrange
        var job = CreateJob(enabled: true);
        _serviceMock
            .PollAsync(Arg.Any<IReadOnlySet<string>?>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromException<StatementMailPollResult>(new InvalidOperationException("imap down")));

        // Act
        var act = () => job.Execute(_contextMock);

        // Assert
        await act.Should().NotThrowAsync();
    }

    private StatementMailSyncJob CreateJob(bool enabled)
    {
        var settings = enabled
            ? new StatementMailSettings { Host = "imap.example.org", UserName = "u", Password = "p", Address = "deed.statements@gmail.com" }
            : new StatementMailSettings();

        return new StatementMailSyncJob(Options.Create(settings), _serviceMock);
    }
}
