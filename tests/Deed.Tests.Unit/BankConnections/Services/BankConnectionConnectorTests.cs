using Deed.Application.Abstractions.Services;
using Deed.Application.Auth;
using Deed.Application.BankConnections.Responses;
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

namespace Deed.Tests.Unit.BankConnections.Services;

public sealed class BankConnectionConnectorTests
{
    private static readonly DateTimeOffset Now = new(2026, 11, 26, 12, 0, 0, TimeSpan.Zero);
    private const string Iban = "UA213223130000026007233566001";

    private readonly IUser _user = Substitute.For<IUser>();
    private readonly IBankConnectionRepository _repository = Substitute.For<IBankConnectionRepository>();
    private readonly ITokenProtector _protector = Substitute.For<ITokenProtector>();
    private readonly IDateTimeProvider _clock = Substitute.For<IDateTimeProvider>();
    private readonly IUnitOfWork _unitOfWork = Substitute.For<IUnitOfWork>();
    private readonly IBankNotificationIngestor _ingestor = Substitute.For<IBankNotificationIngestor>();
    private readonly IBankConnectionCapitalGenerator _generator = Substitute.For<IBankConnectionCapitalGenerator>();
    private readonly IBankBackfillTrigger _trigger = Substitute.For<IBankBackfillTrigger>();
    private readonly IMonobankWebhookRegistrar _webhook = Substitute.For<IMonobankWebhookRegistrar>();
    private readonly BankConnectionConnector _connector;

    public BankConnectionConnectorTests()
    {
        _user.Id.Returns("owner");
        _clock.UtcNow.Returns(Now);
        _protector.Protect(Arg.Any<string>()).Returns(call => $"enc:{call.Arg<string>()}");
        _repository
            .GetAsync(Arg.Any<BankConnectionByAccountSpecification>(), Arg.Any<CancellationToken>())
            .Returns((BankConnection?)null);

        _connector = new BankConnectionConnector(_user, _repository, _protector, _clock, _unitOfWork, _ingestor, _generator, _trigger, _webhook);
    }

    [Fact]
    public async Task ConnectAsync_NewMonobankConnection_SavesItRegistersTheWebhookStagesHistoryAndStartsTheBackfill()
    {
        // Arrange
        var history = new List<BankTransaction> { Transaction("mono:1") };
        var draft = Draft(BankProvider.Monobank, "acc-1", history);

        // Act
        var result = await _connector.ConnectAsync(draft, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        _repository.Received(1).Create(Arg.Is<BankConnection>(c =>
            c.Provider == BankProvider.Monobank
            && c.EncryptedToken == "enc:secret"
            && c.AccountIban == Iban
            && c.ProviderAccountId == "acc-1"
            && c.Label == "Default"
            && c.Currency == "UAH"
            && c.Status == BankConnectionStatus.Active
            && c.LastSyncAt == Now));
        await _webhook.Received(1).RegisterAsync(Arg.Any<BankConnection>(), "secret", Arg.Any<CancellationToken>());
        await _ingestor.Received(1).StageHistoryAsync("owner", "Default", Arg.Any<int?>(), "UAH", history, Arg.Any<CancellationToken>());
        await _trigger.Received(1).TriggerAsync(Arg.Any<CancellationToken>());
        await _unitOfWork.Received(2).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ConnectAsync_NewConnection_StartsTheFullHistoryWalkAtTheEndOfTheStagedWindow()
    {
        // Arrange
        BankConnection? created = null;
        _repository.When(r => r.Create(Arg.Any<BankConnection>())).Do(call => created = call.Arg<BankConnection>());
        var draft = Draft(BankProvider.PrivatAutoclient, null, []);

        // Act
        await _connector.ConnectAsync(draft, CancellationToken.None);

        // Assert
        created.Should().NotBeNull();
        created!.BackfillStartedAt.Should().Be(draft.HistoryStart);
        created.BackfillCursor.Should().Be(draft.HistoryStart);
        created.BackfillFrom.Should().Be(Now.AddDays(-3650));
    }

    [Fact]
    public async Task ConnectAsync_Privat_DoesNotTouchTheMonobankWebhook()
    {
        // Act
        await _connector.ConnectAsync(Draft(BankProvider.PrivatAutoclient, null, []), CancellationToken.None);

        // Assert
        await _webhook.DidNotReceive().RegisterAsync(Arg.Any<BankConnection>(), Arg.Any<string>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ConnectAsync_ExistingConnection_UpdatesTokenAndStatusButKeepsItsLabelAndAccountId()
    {
        // Arrange
        var existing = new BankConnection(7)
        {
            Provider = BankProvider.Monobank,
            EncryptedToken = "old",
            AccountIban = Iban,
            ProviderAccountId = "acc-1",
            Label = "My card",
            Currency = "USD",
            Status = BankConnectionStatus.TokenInvalid,
            LastSyncAt = Now.AddDays(-9),
            BackfillCursor = Now.AddDays(-40),
            BackfillFrom = Now.AddDays(-400)
        };
        _repository
            .GetAsync(Arg.Any<BankConnectionByAccountSpecification>(), Arg.Any<CancellationToken>())
            .Returns(existing);
        var draft = Draft(BankProvider.Monobank, null, []) with { Label = null, Currency = null };

        // Act
        await _connector.ConnectAsync(draft, CancellationToken.None);

        // Assert
        existing.EncryptedToken.Should().Be("enc:secret");
        existing.Status.Should().Be(BankConnectionStatus.Active);
        existing.Label.Should().Be("My card");
        existing.Currency.Should().Be("USD");
        existing.ProviderAccountId.Should().Be("acc-1");
        existing.LastSyncAt.Should().Be(Now);
        existing.BackfillCursor.Should().Be(Now.AddDays(-40));
        existing.BackfillFrom.Should().Be(Now.AddDays(-400));
        _repository.DidNotReceive().Create(Arg.Any<BankConnection>());
    }

    [Fact]
    public async Task CompleteAsync_GenerateCapital_GeneratesWithTheBalanceThenStartsTheBackfill()
    {
        // Arrange
        var connection = new BankConnection(3) { Provider = BankProvider.Monobank, EncryptedToken = "e", AccountIban = Iban };
        _generator
            .GenerateAsync(connection, 250.5m, Arg.Any<CancellationToken>())
            .Returns(Result.Success(new BankCapitalGenerationResponse(1, 0)));

        // Act
        var result = await _connector.CompleteAsync(connection, true, 250.5m, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        await _generator.Received(1).GenerateAsync(connection, 250.5m, Arg.Any<CancellationToken>());
        await _trigger.Received(1).TriggerAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task CompleteAsync_GenerationFails_ReturnsTheErrorAndDoesNotStartTheBackfill()
    {
        // Arrange
        var connection = new BankConnection(3) { Provider = BankProvider.Monobank, EncryptedToken = "e", AccountIban = Iban };
        _generator
            .GenerateAsync(connection, Arg.Any<decimal?>(), Arg.Any<CancellationToken>())
            .Returns(Result.Failure<BankCapitalGenerationResponse>(DomainErrors.Bank.CapitalCurrencyUnknown));

        // Act
        var result = await _connector.CompleteAsync(connection, true, null, CancellationToken.None);

        // Assert
        result.Errors.Should().Contain(DomainErrors.Bank.CapitalCurrencyUnknown);
        await _trigger.DidNotReceive().TriggerAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task CompleteAsync_CapitalAlreadyGenerated_StillSucceedsAndStartsTheBackfill()
    {
        // Arrange
        var connection = new BankConnection(3) { Provider = BankProvider.Monobank, EncryptedToken = "e", AccountIban = Iban };
        _generator
            .GenerateAsync(connection, Arg.Any<decimal?>(), Arg.Any<CancellationToken>())
            .Returns(Result.Failure<BankCapitalGenerationResponse>(DomainErrors.Bank.CapitalAlreadyGenerated));

        // Act
        var result = await _connector.CompleteAsync(connection, true, null, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        await _trigger.Received(1).TriggerAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task CompleteAsync_NoCapitalRequested_OnlyStartsTheBackfill()
    {
        // Arrange
        var connection = new BankConnection(3) { Provider = BankProvider.Monobank, EncryptedToken = "e", AccountIban = Iban };

        // Act
        var result = await _connector.CompleteAsync(connection, false, null, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        await _generator.DidNotReceive().GenerateAsync(Arg.Any<BankConnection>(), Arg.Any<decimal?>(), Arg.Any<CancellationToken>());
        await _trigger.Received(1).TriggerAsync(Arg.Any<CancellationToken>());
    }

    private static BankConnectionDraft Draft(
        BankProvider provider,
        string? accountId,
        IReadOnlyCollection<BankTransaction> history)
        => new(provider, "secret", Iban, accountId, "Default", null, "uah", history, Now.AddDays(-30), false, null);

    private static BankTransaction Transaction(string id)
        => new(id, BankTransactionDirection.Outgoing, 10m, "UAH", "Shop", null, Now.AddDays(-1));
}
