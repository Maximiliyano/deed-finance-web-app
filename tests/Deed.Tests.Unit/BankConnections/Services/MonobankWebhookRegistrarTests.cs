using Deed.Application.Abstractions.Settings;
using Deed.Application.BankConnections.Service;
using Deed.Application.BankConnections.Specifications;
using Deed.Domain.Entities;
using Deed.Domain.Enums;
using Deed.Domain.Errors;
using Deed.Domain.Repositories;
using Deed.Domain.Results;
using FluentAssertions;
using Microsoft.Extensions.Options;
using NSubstitute;

namespace Deed.Tests.Unit.BankConnections.Services;

public sealed class MonobankWebhookRegistrarTests
{
    private readonly IMonobankService _bankMock = Substitute.For<IMonobankService>();
    private readonly IBankConnectionRepository _repositoryMock = Substitute.For<IBankConnectionRepository>();

    public MonobankWebhookRegistrarTests()
    {
        _bankMock.SetWebhookAsync(Arg.Any<string>(), Arg.Any<Uri>(), Arg.Any<CancellationToken>()).Returns(Result.Success());
        _repositoryMock
            .GetAsync(Arg.Any<MonobankWebhookKeySpecification>(), Arg.Any<CancellationToken>())
            .Returns((BankConnection?)null);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("http://deed.example")]
    [InlineData("not a url")]
    public async Task RegisterAsync_NoHttpsBaseUrl_IsDisabledAndCallsNothing(string? publicBase)
    {
        // Arrange
        var registrar = Create(publicBase);
        var connection = Connection();

        // Act
        var registered = await registrar.RegisterAsync(connection, "token", CancellationToken.None);

        // Assert
        registrar.IsEnabled.Should().BeFalse();
        registered.Should().BeFalse();
        connection.WebhookKey.Should().BeNull();
        await _bankMock.DidNotReceive().SetWebhookAsync(Arg.Any<string>(), Arg.Any<Uri>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task RegisterAsync_FirstConnection_GeneratesAKeyAndRegistersItsUrl()
    {
        // Arrange
        var registrar = Create("https://deed.example/ignored/path");
        var connection = Connection();

        // Act
        var registered = await registrar.RegisterAsync(connection, "token", CancellationToken.None);

        // Assert
        registered.Should().BeTrue();
        registrar.IsEnabled.Should().BeTrue();
        connection.WebhookKey.Should().MatchRegex("^[0-9a-f]{64}$");
        await _bankMock.Received(1).SetWebhookAsync(
            "token",
            Arg.Is<Uri>(u => u.AbsoluteUri == $"https://deed.example/api/bank-webhooks/monobank?key={connection.WebhookKey}"),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task RegisterAsync_TwoNewConnections_GetDifferentKeys()
    {
        // Arrange
        var registrar = Create("https://deed.example");
        var first = Connection();
        var second = Connection();

        // Act
        await registrar.RegisterAsync(first, "token", CancellationToken.None);
        await registrar.RegisterAsync(second, "token", CancellationToken.None);

        // Assert
        first.WebhookKey.Should().NotBe(second.WebhookKey);
    }

    [Fact]
    public async Task RegisterAsync_ConnectionAlreadyHasAKey_RegistersThatSameKey()
    {
        // Arrange
        var registrar = Create("https://deed.example");
        var connection = Connection();
        connection.WebhookKey = "existing-key";

        // Act
        var registered = await registrar.RegisterAsync(connection, "new-token", CancellationToken.None);

        // Assert
        registered.Should().BeTrue();
        connection.WebhookKey.Should().Be("existing-key");
        await _bankMock.Received(1).SetWebhookAsync(
            "new-token",
            Arg.Is<Uri>(u => u.Query == "?key=existing-key"),
            Arg.Any<CancellationToken>());
        await _repositoryMock.DidNotReceive().GetAsync(Arg.Any<MonobankWebhookKeySpecification>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task RegisterAsync_UserAlreadyHasAKeyOnAnotherAccount_ReusesIt()
    {
        // Arrange
        var registrar = Create("https://deed.example");
        var sibling = Connection();
        sibling.WebhookKey = "shared-key";
        _repositoryMock.GetAsync(Arg.Any<MonobankWebhookKeySpecification>(), Arg.Any<CancellationToken>()).Returns(sibling);
        var connection = Connection();

        // Act
        await registrar.RegisterAsync(connection, "token", CancellationToken.None);

        // Assert
        connection.WebhookKey.Should().Be("shared-key");
    }

    [Theory]
    [MemberData(nameof(Failures))]
    public async Task RegisterAsync_BankRejects_LeavesTheConnectionOnPolling(Error error)
    {
        // Arrange
        var registrar = Create("https://deed.example");
        var connection = Connection();
        _bankMock.SetWebhookAsync(Arg.Any<string>(), Arg.Any<Uri>(), Arg.Any<CancellationToken>()).Returns(Result.Failure(error));

        // Act
        var registered = await registrar.RegisterAsync(connection, "token", CancellationToken.None);

        // Assert
        registered.Should().BeFalse();
        connection.WebhookKey.Should().BeNull();
    }

    [Theory]
    [InlineData(30, 30)]
    [InlineData(5, 5)]
    [InlineData(0, 1)]
    [InlineData(-4, 1)]
    public void FallbackSyncInterval_IsAtLeastOneMinute(
        int minutes,
        int expected)
    {
        // Arrange
        var registrar = Create("https://deed.example", minutes);

        // Act
        var interval = registrar.FallbackSyncInterval;

        // Assert
        interval.Should().Be(TimeSpan.FromMinutes(expected));
    }

    public static TheoryData<Error> Failures()
        => new() { DomainErrors.Bank.TokenInvalid, DomainErrors.Bank.RateLimited, DomainErrors.HttpClient.Execution };

    private MonobankWebhookRegistrar Create(
        string? publicBase,
        int fallbackMinutes = 30)
        => new(
            _bankMock,
            _repositoryMock,
            Options.Create(new MonobankWebhookSettings { PublicBaseUrl = publicBase, FallbackSyncMinutes = fallbackMinutes }));

    private static BankConnection Connection()
        => new()
        {
            Provider = BankProvider.Monobank,
            EncryptedToken = "enc",
            AccountIban = "UA213223130000026007233566001",
            ProviderAccountId = "acc-1",
            Status = BankConnectionStatus.Active,
            CreatedBy = "owner"
        };
}
