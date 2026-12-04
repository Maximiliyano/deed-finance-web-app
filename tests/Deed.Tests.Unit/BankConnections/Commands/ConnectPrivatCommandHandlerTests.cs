using Deed.Application.BankConnections.Responses;
using Deed.Application.Abstractions.Services;
using Deed.Application.Auth;
using Deed.Application.BankConnections.Commands.ConnectPrivat;
using Deed.Application.BankConnections.Service;
using Deed.Application.BankConnections.Specifications;
using Deed.Domain.Entities;
using Deed.Domain.Enums;
using Deed.Domain.Errors;
using Deed.Domain.Providers;
using Deed.Domain.Repositories;
using Deed.Domain.Results;
using FluentAssertions;
using NSubstitute;

namespace Deed.Tests.Unit.BankConnections.Commands;

public sealed class ConnectPrivatCommandHandlerTests
{
    private static readonly DateTimeOffset Now = new(2026, 11, 26, 12, 0, 0, TimeSpan.Zero);
    private const string Iban = "UA213223130000026007233566001";

    private readonly IUser _userMock = Substitute.For<IUser>();
    private readonly IBankConnectionRepository _repositoryMock = Substitute.For<IBankConnectionRepository>();
    private readonly IPrivatAutoclientService _bankMock = Substitute.For<IPrivatAutoclientService>();
    private readonly IBankNotificationIngestor _syncMock = Substitute.For<IBankNotificationIngestor>();
    private readonly IMonobankWebhookRegistrar _webhookMock = Substitute.For<IMonobankWebhookRegistrar>();
    private readonly ITokenProtector _protectorMock = Substitute.For<ITokenProtector>();
    private readonly IDateTimeProvider _clockMock = Substitute.For<IDateTimeProvider>();
    private readonly IUnitOfWork _unitOfWorkMock = Substitute.For<IUnitOfWork>();
    private readonly IBankBackfillTrigger _triggerMock = Substitute.For<IBankBackfillTrigger>();
    private readonly IBankConnectionCapitalGenerator _generatorMock = Substitute.For<IBankConnectionCapitalGenerator>();

    private readonly ConnectPrivatCommandHandler _handler;

    public ConnectPrivatCommandHandlerTests()
    {
        _userMock.Id.Returns("testuser");
        _clockMock.UtcNow.Returns(Now);
        _protectorMock.Protect(Arg.Any<string>()).Returns(call => $"enc:{call.Arg<string>()}");

        _handler = new ConnectPrivatCommandHandler(
            _bankMock, _clockMock, new BankConnectionConnector(_userMock, _repositoryMock, _protectorMock, _clockMock, _unitOfWorkMock, _syncMock, _generatorMock, _triggerMock, _webhookMock));
    }

    [Fact]
    public async Task Handle_GenerateCapital_GeneratesForCreatedConnection()
    {
        // Arrange
        ReturnBankSuccess();
        _repositoryMock.GetAsync(Arg.Any<BankConnectionByAccountSpecification>(), Arg.Any<CancellationToken>())
            .Returns((BankConnection?)null);
        _generatorMock
            .GenerateAsync(Arg.Any<BankConnection>(), Arg.Any<decimal?>(), Arg.Any<CancellationToken>())
            .Returns(Result.Success(new BankCapitalGenerationResponse(3, 0)));

        // Act
        var result = await _handler.Handle(new ConnectPrivatCommand("secret", Iban, null, "UAH", true), CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        await _generatorMock.Received(1).GenerateAsync(Arg.Is<BankConnection>(c => c.AccountIban == Iban), null, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_GenerateCapitalFails_ReturnsError()
    {
        // Arrange
        ReturnBankSuccess();
        _repositoryMock.GetAsync(Arg.Any<BankConnectionByAccountSpecification>(), Arg.Any<CancellationToken>())
            .Returns((BankConnection?)null);
        _generatorMock
            .GenerateAsync(Arg.Any<BankConnection>(), Arg.Any<decimal?>(), Arg.Any<CancellationToken>())
            .Returns(Result.Failure<BankCapitalGenerationResponse>(DomainErrors.Bank.CapitalCurrencyUnknown));

        // Act
        var result = await _handler.Handle(new ConnectPrivatCommand("secret", Iban, null, null, true), CancellationToken.None);

        // Assert
        result.Errors.Should().Contain(DomainErrors.Bank.CapitalCurrencyUnknown);
    }

    [Fact]
    public async Task Handle_NoGenerateFlag_DoesNotGenerateCapital()
    {
        // Arrange
        ReturnBankSuccess();
        _repositoryMock.GetAsync(Arg.Any<BankConnectionByAccountSpecification>(), Arg.Any<CancellationToken>())
            .Returns((BankConnection?)null);

        // Act
        await _handler.Handle(new ConnectPrivatCommand("secret", Iban), CancellationToken.None);

        // Assert
        await _generatorMock.DidNotReceive().GenerateAsync(Arg.Any<BankConnection>(), Arg.Any<decimal?>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ValidToken_CreatesEncryptedConnection()
    {
        // Arrange
        ReturnBankSuccess();
        _repositoryMock.GetAsync(Arg.Any<BankConnectionByAccountSpecification>(), Arg.Any<CancellationToken>())
            .Returns((BankConnection?)null);

        // Act
        var result = await _handler.Handle(new ConnectPrivatCommand(" secret ", "ua21 3223 1300 0002 6007 2335 6600 1"), CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();

        _repositoryMock.Received(1).Create(Arg.Is<BankConnection>(c =>
            c.EncryptedToken == "enc:secret" &&
            c.AccountIban == Iban &&
            c.Status == BankConnectionStatus.Active &&
            c.Provider == BankProvider.PrivatAutoclient &&
            c.LastSyncAt == Now));
        await _unitOfWorkMock.Received(2).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ValidToken_ImportsLastThirtyDaysAsHistory()
    {
        // Arrange
        var history = new List<BankTransaction> { new("1", BankTransactionDirection.Incoming, 10m, "UAH", "Shop", null, Now.AddDays(-5)) };
        _bankMock
            .GetTransactionsAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<DateTimeOffset>(), Arg.Any<DateTimeOffset>(), Arg.Any<CancellationToken>())
            .Returns(Result.Success<IReadOnlyList<BankTransaction>>(history));
        _repositoryMock.GetAsync(Arg.Any<BankConnectionByAccountSpecification>(), Arg.Any<CancellationToken>())
            .Returns((BankConnection?)null);

        // Act
        await _handler.Handle(new ConnectPrivatCommand("secret", Iban, "Biz"), CancellationToken.None);

        // Assert
        await _bankMock.Received(1).GetTransactionsAsync("secret", Iban, Now.AddDays(-30), Now, Arg.Any<CancellationToken>());
        await _syncMock.Received(1).StageHistoryAsync("testuser", "Biz", Arg.Any<int?>(), Arg.Any<string?>(), history, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_NewConnection_StartsFullHistoryBackfillAfterTheFirstChunk()
    {
        // Arrange
        ReturnBankSuccess();
        _repositoryMock.GetAsync(Arg.Any<BankConnectionByAccountSpecification>(), Arg.Any<CancellationToken>())
            .Returns((BankConnection?)null);

        // Act
        await _handler.Handle(new ConnectPrivatCommand("secret", Iban), CancellationToken.None);

        // Assert
        _repositoryMock.Received(1).Create(Arg.Is<BankConnection>(c =>
            c.BackfillFrom == Now.AddDays(-3650) && c.BackfillCursor == Now.AddDays(-30) && c.BackfillStartedAt == Now.AddDays(-30)));
    }

    [Fact]
    public async Task Handle_InvalidToken_ReturnsFailureAndDoesNotSave()
    {
        // Arrange
        _bankMock
            .GetTransactionsAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<DateTimeOffset>(), Arg.Any<DateTimeOffset>(), Arg.Any<CancellationToken>())
            .Returns(Result.Failure<IReadOnlyList<BankTransaction>>(DomainErrors.Bank.TokenInvalid));

        // Act
        var result = await _handler.Handle(new ConnectPrivatCommand("bad", Iban), CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.Errors.Should().Contain(DomainErrors.Bank.TokenInvalid);

        _repositoryMock.DidNotReceive().Create(Arg.Any<BankConnection>());
        _protectorMock.DidNotReceive().Protect(Arg.Any<string>());
        await _unitOfWorkMock.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ExistingConnection_ReactivatesAndUpdatesToken()
    {
        // Arrange
        ReturnBankSuccess();
        var existing = new BankConnection(5)
        {
            EncryptedToken = "old",
            AccountIban = Iban,
            Status = BankConnectionStatus.TokenInvalid,
            LastSyncAt = Now.AddDays(-10)
        };
        _repositoryMock.GetAsync(Arg.Any<BankConnectionByAccountSpecification>(), Arg.Any<CancellationToken>())
            .Returns(existing);

        // Act
        var result = await _handler.Handle(new ConnectPrivatCommand("fresh", Iban), CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        existing.EncryptedToken.Should().Be("enc:fresh");
        existing.AccountIban.Should().Be(Iban);
        existing.Status.Should().Be(BankConnectionStatus.Active);
        existing.LastSyncAt.Should().Be(Now);

        _repositoryMock.DidNotReceive().Create(Arg.Any<BankConnection>());
        await _unitOfWorkMock.Received(2).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Theory]
    [InlineData(null, "Business")]
    [InlineData(" FOP ", "FOP")]
    public async Task Handle_NewConnection_UsesDefaultOrProvidedLabel(
        string? label,
        string expected)
    {
        // Arrange
        ReturnBankSuccess();
        _repositoryMock.GetAsync(Arg.Any<BankConnectionByAccountSpecification>(), Arg.Any<CancellationToken>())
            .Returns((BankConnection?)null);

        // Act
        await _handler.Handle(new ConnectPrivatCommand("secret", Iban, label), CancellationToken.None);

        // Assert
        _repositoryMock.Received(1).Create(Arg.Is<BankConnection>(c => c.Label == expected));
    }

    private void ReturnBankSuccess()
        => _bankMock
            .GetTransactionsAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<DateTimeOffset>(), Arg.Any<DateTimeOffset>(), Arg.Any<CancellationToken>())
            .Returns(Result.Success<IReadOnlyList<BankTransaction>>([]));

    [Fact]
    public async Task Handle_NewConnection_StartsTheHistoryJobRightAway()
    {
        // Arrange
        ReturnBankSuccess();
        _repositoryMock.GetAsync(Arg.Any<BankConnectionByAccountSpecification>(), Arg.Any<CancellationToken>())
            .Returns((BankConnection?)null);

        // Act
        await _handler.Handle(new ConnectPrivatCommand("secret", Iban), CancellationToken.None);

        // Assert
        await _triggerMock.Received(1).TriggerAsync(Arg.Any<CancellationToken>());
    }

    [Theory]
    [InlineData(null, null)]
    [InlineData(" uah ", "UAH")]
    public async Task Handle_NewConnection_StoresTheAccountCurrency(
        string? currency,
        string? expected)
    {
        // Arrange
        ReturnBankSuccess();
        _repositoryMock.GetAsync(Arg.Any<BankConnectionByAccountSpecification>(), Arg.Any<CancellationToken>())
            .Returns((BankConnection?)null);

        // Act
        await _handler.Handle(new ConnectPrivatCommand("secret", Iban, null, currency), CancellationToken.None);

        // Assert
        _repositoryMock.Received(1).Create(Arg.Is<BankConnection>(c => c.Currency == expected));
        await _syncMock.Received(1).StageHistoryAsync("testuser", Arg.Any<string>(), Arg.Any<int?>(), Arg.Is<string?>(c => c == expected), Arg.Any<IReadOnlyCollection<BankTransaction>>(), Arg.Any<CancellationToken>());
    }
}
