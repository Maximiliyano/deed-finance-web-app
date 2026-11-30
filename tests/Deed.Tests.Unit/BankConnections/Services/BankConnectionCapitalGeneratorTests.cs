using Deed.Application.BankConnections.Responses;
using Deed.Application.BankNotifications.Import;
using Deed.Application.Abstractions.Services;
using Deed.Application.Auth;
using Deed.Application.BankConnections.Service;
using Deed.Domain.Entities;
using Deed.Domain.Enums;
using Deed.Domain.Errors;
using Deed.Domain.Providers;
using Deed.Domain.Repositories;
using Deed.Domain.Results;
using FluentAssertions;
using NSubstitute;
using NSubstitute.ExceptionExtensions;

namespace Deed.Tests.Unit.BankConnections.Services;

public sealed class BankConnectionCapitalGeneratorTests
{
    private static readonly DateTimeOffset Now = new(2026, 11, 26, 12, 0, 0, TimeSpan.Zero);
    private const string Iban = "UA213223130000026007233566001";

    private readonly IUser _user = Substitute.For<IUser>();
    private readonly ICapitalRepository _capitals = Substitute.For<ICapitalRepository>();
    private readonly IBankConnectionRepository _connections = Substitute.For<IBankConnectionRepository>();
    private readonly IBankAccountRepository _accounts = Substitute.For<IBankAccountRepository>();
    private readonly IBankAccountRefreshService _refresh = Substitute.For<IBankAccountRefreshService>();
    private readonly IMonobankService _monobank = Substitute.For<IMonobankService>();
    private readonly ITokenProtector _protector = Substitute.For<ITokenProtector>();
    private readonly IDateTimeProvider _clock = Substitute.For<IDateTimeProvider>();
    private readonly IUnitOfWork _unitOfWork = Substitute.For<IUnitOfWork>();
    private readonly IBankHistoryCapitalImporter _historyImporter = Substitute.For<IBankHistoryCapitalImporter>();
    private readonly BankConnectionCapitalGenerator _sut;

    public BankConnectionCapitalGeneratorTests()
    {
        _user.Id.Returns("owner");
        _clock.UtcNow.Returns(Now);
        _capitals.GetAsync(Arg.Any<ISpecification<Capital>>(), Arg.Any<CancellationToken>()).Returns((Capital?)null);
        _accounts.GetAllAsync(Arg.Any<ISpecification<BankAccount>>(), Arg.Any<CancellationToken>()).Returns(new List<BankAccount>());
        _capitals.When(c => c.Create(Arg.Any<Capital>())).Do(call => call.Arg<Capital>().Id = 42);
        _historyImporter.ImportAsync(Arg.Any<BankConnection>(), Arg.Any<DateTimeOffset?>(), Arg.Any<bool>(), Arg.Any<CancellationToken>()).Returns(BankHistoryImportResult.Empty);

        _historyImporter.RematchAsync(Arg.Any<BankConnection>(), Arg.Any<CancellationToken>()).Returns(BankHistoryImportResult.Empty);

        _sut = new BankConnectionCapitalGenerator(_user, _capitals, _connections, _accounts, _refresh, _monobank, _protector, _clock, _unitOfWork, _historyImporter);
    }

    [Fact]
    public async Task GenerateAsync_PrivatWithFreshBalance_CreatesManagedCapitalAndLinksConnection()
    {
        // Arrange
        var connection = PrivatConnection();
        ReturnAccounts(new BankAccount(1) { Iban = Iban, Currency = "UAH", Balance = 1234.5m, LastRefreshedAt = Now.AddMinutes(-10) });

        // Act
        var result = await _sut.GenerateAsync(connection, null, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Value.CapitalId.Should().Be(42);
        _capitals.Received(1).Create(Arg.Is<Capital>(c =>
            c.IsManaged && c.BankConnectionId == 7 && c.Balance == 1234.5m && c.Currency == CurrencyType.UAH && c.Name == "Business" && c.IncludeInTotal && !c.OnlyForSavings));
        connection.CapitalId.Should().Be(42);
        connection.AutoImport.Should().BeTrue();
        await _refresh.DidNotReceive().RefreshUserAsync(Arg.Any<string>(), Arg.Any<CancellationToken>());
        await _unitOfWork.Received(2).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task GenerateAsync_PrivatWithStaleBalance_RefreshesAccountsFirst()
    {
        // Arrange
        var connection = PrivatConnection();
        var stale = new BankAccount(1) { Iban = Iban, Currency = "UAH", Balance = 1m, LastRefreshedAt = Now.AddDays(-1) };
        var fresh = new BankAccount(1) { Iban = Iban, Currency = "UAH", Balance = 999m, LastRefreshedAt = Now };
        _accounts.GetAllAsync(Arg.Any<ISpecification<BankAccount>>(), Arg.Any<CancellationToken>())
            .Returns(new List<BankAccount> { stale }, new List<BankAccount> { fresh });

        // Act
        var result = await _sut.GenerateAsync(connection, null, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        await _refresh.Received(1).RefreshUserAsync("owner", Arg.Any<CancellationToken>());
        _capitals.Received(1).Create(Arg.Is<Capital>(c => c.Balance == 999m));
    }

    [Fact]
    public async Task GenerateAsync_MonobankWithKnownBalance_UsesItWithoutCallingTheBank()
    {
        // Arrange
        var connection = new BankConnection(7) { EncryptedToken = "enc", AccountIban = Iban, ProviderAccountId = "acc", Provider = BankProvider.Monobank, Label = "Black", Currency = "USD" };

        // Act
        var result = await _sut.GenerateAsync(connection, 77.7m, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        _capitals.Received(1).Create(Arg.Is<Capital>(c => c.Balance == 77.7m && c.Currency == CurrencyType.USD));
        await _monobank.DidNotReceive().GetAccountsAsync(Arg.Any<string>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task GenerateAsync_MonobankWithoutKnownBalance_ReadsItFromClientInfo()
    {
        // Arrange
        var connection = new BankConnection(7) { EncryptedToken = "enc", AccountIban = Iban, ProviderAccountId = "acc", Provider = BankProvider.Monobank, Label = "Black", Currency = "UAH" };
        _protector.Unprotect("enc").Returns("secret");
        _monobank.GetAccountsAsync("secret", Arg.Any<CancellationToken>())
            .Returns(Result.Success<IReadOnlyList<MonobankAccount>>([new MonobankAccount("acc", Iban, "UAH", null, "black", 310m)]));

        // Act
        var result = await _sut.GenerateAsync(connection, null, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        _capitals.Received(1).Create(Arg.Is<Capital>(c => c.Balance == 310m));
    }

    [Fact]
    public async Task GenerateAsync_MailConnection_StartsWithZeroBalance()
    {
        // Arrange
        var connection = new BankConnection(7) { EncryptedToken = string.Empty, AccountIban = Iban, Provider = BankProvider.PrivatMail, Label = "Privat24 6001", Currency = "UAH" };

        // Act
        var result = await _sut.GenerateAsync(connection, null, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        _capitals.Received(1).Create(Arg.Is<Capital>(c => c.Balance == 0m && c.IsManaged));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("XXX")]
    [InlineData("980")]
    public async Task GenerateAsync_UnknownCurrency_Fails(string? currency)
    {
        // Arrange
        var connection = new BankConnection(7) { EncryptedToken = string.Empty, AccountIban = Iban, Provider = BankProvider.PrivatMail, Label = "Mail", Currency = currency };

        // Act
        var result = await _sut.GenerateAsync(connection, null, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.Errors.Should().Contain(DomainErrors.Bank.CapitalCurrencyUnknown);
        _capitals.DidNotReceive().Create(Arg.Any<Capital>());
    }

    [Fact]
    public async Task GenerateAsync_ManagedCapitalExists_ReturnsConflictWithoutDuplicating()
    {
        // Arrange
        var connection = PrivatConnection();
        _capitals.GetAsync(Arg.Any<ISpecification<Capital>>(), Arg.Any<CancellationToken>())
            .Returns(new Capital(5) { Name = "Business", Balance = 1m, Currency = CurrencyType.UAH, IsManaged = true, BankConnectionId = 7 });

        // Act
        var result = await _sut.GenerateAsync(connection, null, CancellationToken.None);

        // Assert
        result.Errors.Should().Contain(DomainErrors.Bank.CapitalAlreadyGenerated);
        _capitals.DidNotReceive().Create(Arg.Any<Capital>());
    }

    [Fact]
    public async Task GenerateAsync_LongLabel_TruncatesCapitalName()
    {
        // Arrange
        var connection = new BankConnection(7)
        {
            EncryptedToken = string.Empty,
            AccountIban = Iban,
            Provider = BankProvider.PrivatMail,
            Label = new string('a', 64),
            Currency = "UAH"
        };

        // Act
        await _sut.GenerateAsync(connection, null, CancellationToken.None);

        // Assert
        _capitals.Received(1).Create(Arg.Is<Capital>(c => c.Name.Length == 32));
    }

    [Fact]
    public async Task GenerateAsync_AfterLinking_AddsStoredHistoryToTheCapitalAndReturnsCounts()
    {
        // Arrange
        var connection = PrivatConnection();
        ReturnAccounts(new BankAccount(1) { Iban = Iban, Currency = "UAH", Balance = 10m, LastRefreshedAt = Now.AddMinutes(-10) });
        _historyImporter
            .ImportAsync(connection, null, true, Arg.Any<CancellationToken>())
            .Returns(new BankHistoryImportResult(12, 2, 1));

        // Act
        var result = await _sut.GenerateAsync(connection, null, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Value.Should().Be(new BankCapitalGenerationResponse(42, 12, 2));
        await _historyImporter.Received(1).ImportAsync(
            Arg.Is<BankConnection>(c => c.CapitalId == 42 && c.AutoImport),
            null,
            true,
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task GenerateAsync_HistoryImportFails_StillReturnsTheCreatedCapital()
    {
        // Arrange
        var connection = PrivatConnection();
        ReturnAccounts(new BankAccount(1) { Iban = Iban, Currency = "UAH", Balance = 10m, LastRefreshedAt = Now.AddMinutes(-10) });
        _historyImporter
            .ImportAsync(Arg.Any<BankConnection>(), Arg.Any<DateTimeOffset?>(), Arg.Any<bool>(), Arg.Any<CancellationToken>())
            .ThrowsAsync(new InvalidOperationException("boom"));

        // Act
        var result = await _sut.GenerateAsync(connection, null, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Value.Should().Be(new BankCapitalGenerationResponse(42, 0, 0));
        connection.CapitalId.Should().Be(42);
    }

    [Fact]
    public async Task GenerateAsync_ManagedCapitalExists_DoesNotImportHistory()
    {
        // Arrange
        var connection = PrivatConnection();
        _capitals.GetAsync(Arg.Any<ISpecification<Capital>>(), Arg.Any<CancellationToken>()).Returns(new Capital(5) { Name = "x", Balance = 0, Currency = CurrencyType.UAH, IsManaged = true });

        // Act
        await _sut.GenerateAsync(connection, null, CancellationToken.None);

        // Assert
        await _historyImporter.DidNotReceive().ImportAsync(Arg.Any<BankConnection>(), Arg.Any<DateTimeOffset?>(), Arg.Any<bool>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task GenerateAsync_AccountWasLinkedBefore_ReusesTheFormerCapitalInsteadOfCreatingADuplicate()
    {
        // Arrange
        var connection = PrivatConnection();
        var former = new Capital(5) { Name = "Business", Balance = 900m, Currency = CurrencyType.UAH, IsManaged = false, BankConnectionId = 3 };
        ReturnAccounts(new BankAccount(1) { Iban = Iban, Currency = "UAH", Balance = 1234.5m, LastRefreshedAt = Now.AddMinutes(-10) });
        _connections.GetAllAsync(Arg.Any<ISpecification<BankConnection>>(), Arg.Any<CancellationToken>()).Returns(new List<BankConnection> { new(3) { EncryptedToken = "old", AccountIban = Iban } });
        _capitals.GetAllAsync(Arg.Any<ISpecification<Capital>>(), Arg.Any<CancellationToken>()).Returns(new List<Capital> { former });

        // Act
        var result = await _sut.GenerateAsync(connection, null, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Value.CapitalId.Should().Be(5);
        _capitals.DidNotReceive().Create(Arg.Any<Capital>());
        former.IsManaged.Should().BeTrue();
        former.BankConnectionId.Should().Be(7);
        former.Balance.Should().Be(1234.5m);
        connection.CapitalId.Should().Be(5);
        connection.AutoImport.Should().BeTrue();
    }

    [Fact]
    public async Task GenerateAsync_FormerConnectionsHaveNoCapital_CreatesANewOne()
    {
        // Arrange
        var connection = PrivatConnection();
        ReturnAccounts(new BankAccount(1) { Iban = Iban, Currency = "UAH", Balance = 10m, LastRefreshedAt = Now.AddMinutes(-10) });
        _connections.GetAllAsync(Arg.Any<ISpecification<BankConnection>>(), Arg.Any<CancellationToken>()).Returns(new List<BankConnection> { new(3) { EncryptedToken = "old", AccountIban = Iban } });
        _capitals.GetAllAsync(Arg.Any<ISpecification<Capital>>(), Arg.Any<CancellationToken>()).Returns(new List<Capital>());

        // Act
        var result = await _sut.GenerateAsync(connection, null, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        _capitals.Received(1).Create(Arg.Is<Capital>(c => c.IsManaged && c.BankConnectionId == 7));
    }

    private static BankConnection PrivatConnection()
        => new(7) { EncryptedToken = "enc", AccountIban = Iban, Provider = BankProvider.PrivatAutoclient, Label = "Business", Currency = "UAH" };

    private void ReturnAccounts(params BankAccount[] accounts)
        => _accounts.GetAllAsync(Arg.Any<ISpecification<BankAccount>>(), Arg.Any<CancellationToken>()).Returns(accounts.ToList());
}
