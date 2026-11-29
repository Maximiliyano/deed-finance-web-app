using Deed.Application.Abstractions.Settings;
using Deed.Application.Auth;
using Deed.Application.BankConnections.Commands.SyncPrivatMail;
using Deed.Application.BankConnections.Specifications;
using Deed.Application.BankConnections.Statements;
using Deed.Domain.Entities;
using Deed.Domain.Enums;
using Deed.Domain.Errors;
using Deed.Domain.Repositories;
using FluentAssertions;
using Microsoft.Extensions.Options;
using NSubstitute;

namespace Deed.Tests.Unit.BankConnections.Commands;

public sealed class SyncPrivatMailCommandHandlerTests
{
    private readonly IUser _userMock = Substitute.For<IUser>();
    private readonly IBankConnectionRepository _repositoryMock = Substitute.For<IBankConnectionRepository>();
    private readonly IStatementMailSyncService _syncServiceMock = Substitute.For<IStatementMailSyncService>();

    public SyncPrivatMailCommandHandlerTests()
    {
        _userMock.Id.Returns("owner");
    }

    [Fact]
    public async Task Handle_MailConnections_PollsOnlyTheirKeysAndReturnsTheCreatedCount()
    {
        // Arrange
        var handler = CreateHandler(enabled: true);
        _repositoryMock
            .GetAllAsync(Arg.Any<ActiveBankConnectionsSpecification>(), Arg.Any<CancellationToken>())
            .Returns([Connection(1, "KEY1"), Connection(2, "KEY2"), Connection(3, null)]);
        _syncServiceMock
            .PollAsync(Arg.Any<IReadOnlySet<string>?>(), Arg.Any<CancellationToken>())
            .Returns(new StatementMailPollResult(5, 2, 7, 3));

        // Act
        var result = await handler.Handle(new SyncPrivatMailCommand(), CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Value.Should().Be(7);
        await _syncServiceMock.Received(1).PollAsync(
            Arg.Is<IReadOnlySet<string>?>(keys => keys != null && keys.Count == 2 && keys.Contains("KEY1") && keys.Contains("KEY2")),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_LoadsOnlyTheCallersActiveMailConnections()
    {
        // Arrange
        var handler = CreateHandler(enabled: true);
        ActiveBankConnectionsSpecification? captured = null;
        _repositoryMock
            .GetAllAsync(Arg.Do<ActiveBankConnectionsSpecification>(s => captured = s), Arg.Any<CancellationToken>())
            .Returns([Connection(1, "KEY1")]);
        _syncServiceMock
            .PollAsync(Arg.Any<IReadOnlySet<string>?>(), Arg.Any<CancellationToken>())
            .Returns(StatementMailPollResult.Empty);

        // Act
        await handler.Handle(new SyncPrivatMailCommand(), CancellationToken.None);

        // Assert
        var matches = captured!.Criteria!.Compile();
        var own = Connection(1, "KEY1", "owner");
        var foreign = Connection(2, "KEY2", "someone");
        var monobank = Connection(3, "KEY3", "owner", BankProvider.Monobank);

        matches(own).Should().BeTrue();
        matches(foreign).Should().BeFalse();
        matches(monobank).Should().BeFalse();
    }

    [Fact]
    public async Task Handle_NoMailConnection_ReturnsNotConnected()
    {
        // Arrange
        var handler = CreateHandler(enabled: true);
        _repositoryMock
            .GetAllAsync(Arg.Any<ActiveBankConnectionsSpecification>(), Arg.Any<CancellationToken>())
            .Returns([]);

        // Act
        var result = await handler.Handle(new SyncPrivatMailCommand(), CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.Errors.Should().Contain(DomainErrors.Bank.MailNotConnected);
        await _syncServiceMock.DidNotReceive().PollAsync(Arg.Any<IReadOnlySet<string>?>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_FeatureDisabled_ReturnsNotConfigured()
    {
        // Arrange
        var handler = CreateHandler(enabled: false);

        // Act
        var result = await handler.Handle(new SyncPrivatMailCommand(), CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.Errors.Should().Contain(DomainErrors.Bank.MailNotConfigured);
        await _repositoryMock.DidNotReceive().GetAllAsync(Arg.Any<ActiveBankConnectionsSpecification>(), Arg.Any<CancellationToken>());
        await _syncServiceMock.DidNotReceive().PollAsync(Arg.Any<IReadOnlySet<string>?>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_MailboxFails_ReturnsSyncFailed()
    {
        // Arrange
        var handler = CreateHandler(enabled: true);
        _repositoryMock
            .GetAllAsync(Arg.Any<ActiveBankConnectionsSpecification>(), Arg.Any<CancellationToken>())
            .Returns([Connection(1, "KEY1")]);
        _syncServiceMock
            .PollAsync(Arg.Any<IReadOnlySet<string>?>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromException<StatementMailPollResult>(new InvalidOperationException("imap down")));

        // Act
        var result = await handler.Handle(new SyncPrivatMailCommand(), CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.Errors.Should().Contain(DomainErrors.Bank.MailSyncFailed);
    }

    private static BankConnection Connection(int id, string? key, string createdBy = "owner", BankProvider provider = BankProvider.PrivatMail)
        => new(id) { EncryptedToken = string.Empty, AccountIban = $"UA{id}", ProviderAccountId = key, Provider = provider, Status = BankConnectionStatus.Active, CreatedBy = createdBy };

    private SyncPrivatMailCommandHandler CreateHandler(bool enabled)
    {
        var settings = enabled
            ? new StatementMailSettings { Host = "imap.example.org", UserName = "u", Password = "p", Address = "deed.statements@gmail.com" }
            : new StatementMailSettings();

        return new SyncPrivatMailCommandHandler(_userMock, _repositoryMock, Options.Create(settings), _syncServiceMock);
    }
}
