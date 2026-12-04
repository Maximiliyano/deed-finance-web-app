using System.Net;
using System.Text;
using Deed.Application.Abstractions.Settings;
using Deed.Application.BankConnections.Service;
using Deed.Domain.Enums;
using Deed.Domain.Errors;
using Deed.Tests.Common.Mocks;
using FluentAssertions;
using Microsoft.Extensions.Options;

namespace Deed.Tests.Unit.BankConnections.Services;

public sealed class PrivatAutoclientServiceTests
{
    private const string Iban = "UA213223130000026007233566001";
    private static readonly DateTimeOffset From = new(2026, 11, 25, 10, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset To = new(2026, 11, 26, 10, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task GetTransactionsAsync_ValidResponse_MapsTransactionsAndSendsTokenHeader()
    {
        // Arrange
        HttpRequestMessage? captured = null;
        var service = CreateService((request, _) =>
        {
            captured = request;
            return Task.FromResult(Json("""
                {
                  "status": "SUCCESS",
                  "exist_next_page": false,
                  "transactions": [
                    { "ID": 1001, "SUM": "150.50", "CCY": "UAH", "TRANTYPE": "D", "AUT_CNTR_NAM": "John", "OSND": "Rent", "DAT_OD": "26.11.2026", "TIM_P": "09:30" },
                    { "REF": "R1", "REFN": "2", "SUM": "20,00", "CCY": "USD", "TRANTYPE": "C", "DATE_TIME_DAT_OD_TIM_P": "26.11.2026 10:15:00" },
                    { "ID": "bad", "SUM": "1", "CCY": "UAH", "TRANTYPE": "X" }
                  ]
                }
                """));
        });

        // Act
        var result = await service.GetTransactionsAsync("secret-token", Iban, From, To, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Value.Should().HaveCount(2);

        var first = result.Value[0];
        first.ExternalId.Should().Be("1001");
        first.Direction.Should().Be(BankTransactionDirection.Outgoing);
        first.Amount.Should().Be(150.50m);
        first.Counterparty.Should().Be("John");
        first.Purpose.Should().Be("Rent");

        var second = result.Value[1];
        second.ExternalId.Should().Be("R1.2");
        second.Direction.Should().Be(BankTransactionDirection.Incoming);
        second.Amount.Should().Be(20m);

        captured!.Headers.GetValues("token").Should().ContainSingle("secret-token");
        captured.RequestUri!.Query.Should().Contain($"iban={Iban}").And.Contain("startDate=25-11-2026");
        captured.Headers.UserAgent.ToString().Should().NotBeEmpty();
    }

    [Fact]
    public async Task GetTransactionsAsync_RowsOfOtherAccounts_AreIgnored()
    {
        // Arrange
        var service = CreateService((_, _) => Task.FromResult(Json("""
            {
              "exist_next_page": false,
              "transactions": [
                { "ID": "own", "SUM": "1", "CCY": "UAH", "TRANTYPE": "D", "AUT_MY_ACC": "UA213223130000026007233566001" },
                { "ID": "own-lower", "SUM": "2", "CCY": "UAH", "TRANTYPE": "D", "AUT_MY_ACC": "ua213223130000026007233566001" },
                { "ID": "foreign", "SUM": "3", "CCY": "USD", "TRANTYPE": "D", "AUT_MY_ACC": "UA213223130000026007233566002" },
                { "ID": "unknown", "SUM": "4", "CCY": "UAH", "TRANTYPE": "C" }
              ]
            }
            """)));

        // Act
        var result = await service.GetTransactionsAsync("t", Iban, From, To, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Value.Select(t => t.ExternalId).Should().Equal("own", "own-lower", "unknown");
    }

    [Theory]
    [InlineData("26007233566001", true)]
    [InlineData("000026007233566001", true)]
    [InlineData("26007233566002", false)]
    [InlineData("UA213223130000026007233566001", true)]
    [InlineData("UA213223130000026007233566002", false)]
    public async Task GetTransactionsAsync_LegacyAccountNumber_IsMatchedAgainstTheIbanTail(
        string own,
        bool kept)
    {
        // Arrange
        var service = CreateService((_, _) => Task.FromResult(Json($$"""
            {
              "exist_next_page": false,
              "transactions": [
                { "ID": "row", "SUM": "1", "CCY": "UAH", "TRANTYPE": "D", "AUT_MY_ACC": "{{own}}" }
              ]
            }
            """)));

        // Act
        var result = await service.GetTransactionsAsync("t", Iban, From, To, CancellationToken.None);

        // Assert
        result.Value.Should().HaveCount(kept ? 1 : 0);
    }

    [Fact]
    public async Task GetTransactionsAsync_RowWithAccount_CarriesTheVerifiedAccount()
    {
        // Arrange
        var service = CreateService((_, _) => Task.FromResult(Json("""
            {
              "exist_next_page": false,
              "transactions": [
                { "ID": "a", "SUM": "1", "CCY": "UAH", "TRANTYPE": "D", "AUT_MY_ACC": "UA213223130000026007233566001" },
                { "ID": "b", "SUM": "2", "CCY": "UAH", "TRANTYPE": "D" }
              ]
            }
            """)));

        // Act
        var result = await service.GetTransactionsAsync("t", Iban, From, To, CancellationToken.None);

        // Assert
        result.Value.Select(t => t.Account).Should().Equal(Iban, null);
    }

    [Fact]
    public async Task GetTransactionsAsync_NoIban_KeepsRowsOfEveryAccount()
    {
        // Arrange
        var service = CreateService((_, _) => Task.FromResult(Json("""
            {
              "exist_next_page": false,
              "transactions": [
                { "ID": "a", "SUM": "1", "CCY": "UAH", "TRANTYPE": "D", "AUT_MY_ACC": "UA213223130000026007233566001" },
                { "ID": "b", "SUM": "2", "CCY": "USD", "TRANTYPE": "D", "AUT_MY_ACC": "UA213223130000026007233566002" }
              ]
            }
            """)));

        // Act
        var result = await service.GetTransactionsAsync("t", string.Empty, From, To, CancellationToken.None);

        // Assert
        result.Value.Select(t => t.ExternalId).Should().Equal("a", "b");
    }

    [Fact]
    public async Task GetTransactionsAsync_NoIban_RequestsAllAccounts()
    {
        // Arrange
        Uri? captured = null;
        var service = CreateService((request, _) =>
        {
            captured = request.RequestUri;
            return Task.FromResult(Json("""{ "exist_next_page": false, "transactions": [] }"""));
        });

        // Act
        var result = await service.GetTransactionsAsync("t", string.Empty, From, To, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        captured!.Query.Should().NotContain("iban=").And.Contain("startDate=25-11-2026");
    }

    [Fact]
    public async Task GetTransactionsAsync_Windows1251Response_DecodesCyrillic()
    {
        // Arrange
        System.Text.Encoding.RegisterProvider(System.Text.CodePagesEncodingProvider.Instance);
        var body = System.Text.Encoding.GetEncoding(1251).GetBytes(
            """{ "exist_next_page": false, "transactions": [ { "ID": "1", "SUM": "5", "CCY": "UAH", "TRANTYPE": "D", "AUT_CNTR_NAM": "Сільпо" } ] }""");
        var service = CreateService((_, _) => Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new ByteArrayContent(body)
        }));

        // Act
        var result = await service.GetTransactionsAsync("t", string.Empty, From, To, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Value.Single().Counterparty.Should().Be("Сільпо");
    }

    [Fact]
    public async Task GetTransactionsAsync_FollowsPagination()
    {
        // Arrange
        var calls = 0;
        var service = CreateService((request, _) =>
        {
            calls++;
            var body = request.RequestUri!.Query.Contains("followId=page2")
                ? """{ "exist_next_page": false, "transactions": [ { "ID": "b", "SUM": "2", "CCY": "UAH", "TRANTYPE": "C" } ] }"""
                : """{ "exist_next_page": true, "next_page_id": "page2", "transactions": [ { "ID": "a", "SUM": "1", "CCY": "UAH", "TRANTYPE": "C" } ] }""";

            return Task.FromResult(Json(body));
        });

        // Act
        var result = await service.GetTransactionsAsync("t", Iban, From, To, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Value.Select(t => t.ExternalId).Should().Equal("a", "b");
        calls.Should().Be(2);
    }

    [Theory]
    [InlineData(HttpStatusCode.Unauthorized)]
    [InlineData(HttpStatusCode.Forbidden)]
    public async Task GetTransactionsAsync_AuthFailure_ReturnsTokenInvalid(HttpStatusCode status)
    {
        // Arrange
        var service = CreateService((_, _) => Task.FromResult(new HttpResponseMessage(status)));

        // Act
        var result = await service.GetTransactionsAsync("t", Iban, From, To, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.Errors.Should().Contain(DomainErrors.Bank.TokenInvalid);
    }

    [Fact]
    public async Task GetTransactionsAsync_TooManyRequests_ReturnsRateLimited()
    {
        // Arrange
        var service = CreateService((_, _) => Task.FromResult(new HttpResponseMessage(HttpStatusCode.TooManyRequests)));

        // Act
        var result = await service.GetTransactionsAsync("t", Iban, From, To, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.Errors.Should().Contain(DomainErrors.Bank.RateLimited);
    }

    [Fact]
    public async Task GetTransactionsAsync_ServerError_ReturnsExecutionFailure()
    {
        // Arrange
        var service = CreateService((_, _) => Task.FromResult(new HttpResponseMessage(HttpStatusCode.InternalServerError)));

        // Act
        var result = await service.GetTransactionsAsync("t", Iban, From, To, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.Errors.Should().Contain(DomainErrors.HttpClient.Execution);
    }

    [Fact]
    public async Task GetTransactionsAsync_HttpException_ReturnsExecutionFailure()
    {
        // Arrange
        var service = CreateService((_, _) => throw new HttpRequestException("boom"));

        // Act
        var result = await service.GetTransactionsAsync("t", Iban, From, To, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.Errors.Should().Contain(DomainErrors.HttpClient.Execution);
    }

    [Fact]
    public async Task GetAccountsAsync_ValidResponse_MapsAccountsAndCallsBalanceEndpoint()
    {
        // Arrange
        HttpRequestMessage? captured = null;
        var service = CreateService((request, _) =>
        {
            captured = request;
            return Task.FromResult(Json("""
                {
                  "status": "SUCCESS",
                  "exist_next_page": false,
                  "balances": [
                    { "acc": "UA213223130000026007233566001", "currency": "UAH", "nameACC": "Main", "balanceOut": "1234,56" },
                    { "acc": "ua213223130000026007233566002", "currency": "USD", "balanceOut": "10.00" },
                    { "acc": "UA213223130000026007233566001", "currency": "UAH" },
                    { "currency": "EUR" }
                  ]
                }
                """));
        });

        // Act
        var result = await service.GetAccountsAsync("secret-token", CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Value.Should().HaveCount(2);
        result.Value[0].Should().Be(new PrivatAccount(Iban, "UAH", "Main", 1234.56m));
        result.Value[1].Iban.Should().Be("UA213223130000026007233566002");
        result.Value[1].Name.Should().BeNull();
        captured!.RequestUri!.AbsolutePath.Should().EndWith("statements/balance/interim");
        captured.Headers.GetValues("token").Should().ContainSingle("secret-token");
    }

    [Fact]
    public async Task GetAccountsAsync_IbanInSeveralCurrencies_LeavesCurrencyUnknown()
    {
        // Arrange
        var service = CreateService((_, _) => Task.FromResult(Json("""
            {
              "balances": [
                { "acc": "UA213223130000026007233566001", "currency": "USD", "balanceOut": "10.00" },
                { "acc": "UA213223130000026007233566001", "currency": "UAH", "balanceOut": "500.00" }
              ]
            }
            """)));

        // Act
        var result = await service.GetAccountsAsync("t", CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Value.Should().ContainSingle().Which.Currency.Should().BeEmpty();
    }

    [Fact]
    public async Task GetAccountsAsync_AuthFailure_ReturnsTokenInvalid()
    {
        // Arrange
        var service = CreateService((_, _) => Task.FromResult(new HttpResponseMessage(HttpStatusCode.Forbidden)));

        // Act
        var result = await service.GetAccountsAsync("t", CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.Errors.Should().Contain(DomainErrors.Bank.TokenInvalid);
    }

    private static PrivatAutoclientService CreateService(Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> sendAsync)
    {
        var handler = new MockHttpMessageHandler(sendAsync);
#pragma warning disable CA2000
        var client = new HttpClient(handler);
#pragma warning restore CA2000
        handler.Dispose();

        return new PrivatAutoclientService(client, Options.Create(new PrivatAutoclientSettings
        {
            BaseUrl = "https://acp.privatbank.ua/api",
            TransactionsPath = "statements/transactions",
            BalancesPath = "statements/balance/interim",
            PageLimit = 100,
            MaxPages = 50,
            PageDelayMs = 0,
            ChunksPerRun = 6,
            ChunkDelayMs = 1000,
            SyncIntervalMinutes = 30
        }));
    }

    private static HttpResponseMessage Json(string body)
        => new(HttpStatusCode.OK) { Content = new StringContent(body, Encoding.UTF8, "application/json") };
}
