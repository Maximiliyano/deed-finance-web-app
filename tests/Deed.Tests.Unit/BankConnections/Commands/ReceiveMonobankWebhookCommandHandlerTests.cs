using System.Text.Json;
using Deed.Application.BankConnections.Commands.ReceiveMonobankWebhook;
using Deed.Application.BankConnections.Service;
using Deed.Application.BankConnections.Specifications;
using Deed.Domain.Entities;
using Deed.Domain.Enums;
using Deed.Domain.Errors;
using Deed.Domain.Repositories;
using FluentAssertions;
using NSubstitute;

namespace Deed.Tests.Unit.BankConnections.Commands;

public sealed class ReceiveMonobankWebhookCommandHandlerTests
{
    private const string Key = "key-1";
    private static readonly DateTimeOffset Now = new(2026, 11, 26, 12, 0, 0, TimeSpan.Zero);

    private readonly IBankConnectionRepository _repositoryMock = Substitute.For<IBankConnectionRepository>();
    private readonly IMonobankService _bankMock = Substitute.For<IMonobankService>();
    private readonly IBankTransactionSyncService _syncMock = Substitute.For<IBankTransactionSyncService>();

    private readonly ReceiveMonobankWebhookCommandHandler _handler;
    private readonly BankConnection _connection = Connection("acc-1", Key);
    private readonly JsonElement _payload = JsonElement.Parse("{}");
    private readonly BankTransaction _transaction = new("mono:tx1", BankTransactionDirection.Outgoing, 150m, "UAH", "Silpo", null, Now);

    public ReceiveMonobankWebhookCommandHandlerTests()
    {
        _repositoryMock
            .GetAllAsync(Arg.Any<MonobankConnectionsByWebhookKeySpecification>(), Arg.Any<CancellationToken>())
            .Returns([_connection]);
        _bankMock.ParseWebhook(Arg.Any<JsonElement>()).Returns(new MonobankWebhookEvent("acc-1", _transaction));
        _syncMock
            .ImportLiveAsync(Arg.Any<BankConnection>(), Arg.Any<IReadOnlyCollection<BankTransaction>>(), Arg.Any<CancellationToken>())
            .Returns(1);

        _handler = new ReceiveMonobankWebhookCommandHandler(_repositoryMock, _bankMock, _syncMock);
    }

    [Fact]
    public async Task Handle_KnownKeyAndAccount_ImportsTheTransactionIntoThatConnection()
    {
        // Arrange
        var command = new ReceiveMonobankWebhookCommand(Key, _payload);

        // Act
        var result = await _handler.Handle(command, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        await _syncMock.Received(1).ImportLiveAsync(
            _connection,
            Arg.Is<IReadOnlyCollection<BankTransaction>>(items => items.Single() == _transaction),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_UnknownKey_ReturnsNotFoundAndImportsNothing()
    {
        // Arrange
        _repositoryMock
            .GetAllAsync(Arg.Any<MonobankConnectionsByWebhookKeySpecification>(), Arg.Any<CancellationToken>())
            .Returns(new List<BankConnection>());

        // Act
        var result = await _handler.Handle(new ReceiveMonobankWebhookCommand("nope", _payload), CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.Errors.Should().Contain(DomainErrors.Bank.WebhookUnknown);
        await ImportedNothing();
    }

    [Fact]
    public async Task Handle_KeyDiffersOnlyByCase_IsTreatedAsUnknown()
    {
        // Arrange
        var command = new ReceiveMonobankWebhookCommand(Key.ToUpperInvariant(), _payload);

        // Act
        var result = await _handler.Handle(command, CancellationToken.None);

        // Assert
        result.Errors.Should().Contain(DomainErrors.Bank.WebhookUnknown);
        await ImportedNothing();
    }

    [Fact]
    public async Task Handle_PayloadIsNotAStatementItem_SucceedsWithoutImporting()
    {
        // Arrange
        _bankMock.ParseWebhook(Arg.Any<JsonElement>()).Returns((MonobankWebhookEvent?)null);

        // Act
        var result = await _handler.Handle(new ReceiveMonobankWebhookCommand(Key, _payload), CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        await ImportedNothing();
    }

    [Fact]
    public async Task Handle_AccountOfAnotherCard_SucceedsWithoutImporting()
    {
        // Arrange
        _bankMock.ParseWebhook(Arg.Any<JsonElement>()).Returns(new MonobankWebhookEvent("someone-elses-account", _transaction));

        // Act
        var result = await _handler.Handle(new ReceiveMonobankWebhookCommand(Key, _payload), CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        await ImportedNothing();
    }

    [Fact]
    public async Task Handle_AccountIdDiffersOnlyByCase_IsNotMatched()
    {
        // Arrange
        _bankMock.ParseWebhook(Arg.Any<JsonElement>()).Returns(new MonobankWebhookEvent("ACC-1", _transaction));

        // Act
        var result = await _handler.Handle(new ReceiveMonobankWebhookCommand(Key, _payload), CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        await ImportedNothing();
    }

    [Fact]
    public async Task Handle_ExcludedConnection_SucceedsWithoutImporting()
    {
        // Arrange
        _connection.IsExcluded = true;

        // Act
        var result = await _handler.Handle(new ReceiveMonobankWebhookCommand(Key, _payload), CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        await ImportedNothing();
    }

    [Fact]
    public async Task Handle_ConnectionWithInvalidToken_SucceedsWithoutImporting()
    {
        // Arrange
        _connection.Status = BankConnectionStatus.TokenInvalid;

        // Act
        var result = await _handler.Handle(new ReceiveMonobankWebhookCommand(Key, _payload), CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        await ImportedNothing();
    }

    [Fact]
    public async Task Handle_SeveralAccountsShareTheKey_ImportsIntoTheOneTheEventNames()
    {
        // Arrange
        var other = Connection("acc-2", Key);
        _repositoryMock
            .GetAllAsync(Arg.Any<MonobankConnectionsByWebhookKeySpecification>(), Arg.Any<CancellationToken>())
            .Returns([_connection, other]);
        _bankMock.ParseWebhook(Arg.Any<JsonElement>()).Returns(new MonobankWebhookEvent("acc-2", _transaction));

        // Act
        var result = await _handler.Handle(new ReceiveMonobankWebhookCommand(Key, _payload), CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        await _syncMock.Received(1).ImportLiveAsync(other, Arg.Any<IReadOnlyCollection<BankTransaction>>(), Arg.Any<CancellationToken>());
        await _syncMock.DidNotReceive().ImportLiveAsync(_connection, Arg.Any<IReadOnlyCollection<BankTransaction>>(), Arg.Any<CancellationToken>());
    }

    private async Task ImportedNothing()
        => await _syncMock.DidNotReceive().ImportLiveAsync(
            Arg.Any<BankConnection>(), Arg.Any<IReadOnlyCollection<BankTransaction>>(), Arg.Any<CancellationToken>());

    private static BankConnection Connection(
        string account,
        string key)
        => new()
        {
            Provider = BankProvider.Monobank,
            EncryptedToken = "enc",
            AccountIban = $"UA{account}",
            ProviderAccountId = account,
            WebhookKey = key,
            Status = BankConnectionStatus.Active,
            CreatedBy = "owner"
        };
}
