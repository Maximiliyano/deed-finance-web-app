using Deed.Application.Abstractions.Caching;
using Deed.Application.Abstractions.Settings;
using Deed.Application.BankNotifications.Ai;
using Deed.Application.BankNotifications.Import;
using Deed.Application.Categories.Response;
using Deed.Domain.Entities;
using Deed.Domain.Enums;
using Deed.Domain.Repositories;
using FluentAssertions;
using Microsoft.Extensions.Options;
using NSubstitute;
using DomainUserSettings = Deed.Domain.Entities.UserSettings;

namespace Deed.Tests.Unit.BankNotifications;

public sealed class AiCategorySuggestionTests
{
    private readonly IUserSettingsRepository _settings = Substitute.For<IUserSettingsRepository>();
    private readonly ICategoryClassifier _classifier = Substitute.For<ICategoryClassifier>();
    private readonly IBankCategorySuggester _categories = Substitute.For<IBankCategorySuggester>();
    private readonly ICacheService _cache = Substitute.For<ICacheService>();

    private readonly CategoryResponse _groceries = new(1, "Groceries", CategoryType.Expenses, 0m, false, null, null);
    private readonly CategoryResponse _cafes = new(2, "Cafes", CategoryType.Expenses, 0m, false, null, null);

    public AiCategorySuggestionTests()
    {
        _settings.GetAsync("owner", Arg.Any<CancellationToken>()).Returns(new DomainUserSettings { AiCategorySuggestionsEnabled = true });
        _categories
            .CategoriesAsync(BankTransactionDirection.Outgoing, Arg.Any<CancellationToken>())
            .Returns(new List<CategoryResponse> { _groceries, _cafes });
        _cache.GetAsync<string>(Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns((string?)null);
        _classifier
            .ClassifyAsync(Arg.Any<CategoryClassificationRequest>(), Arg.Any<CancellationToken>())
            .Returns("Groceries");
    }

    [Fact]
    public async Task SuggestAsync_OptedInAndEnabled_ReturnsTheCategoryTheClassifierChose()
    {
        // Arrange
        var sut = Create();

        // Act
        var suggestion = await sut.SuggestAsync(Row(), CancellationToken.None);

        // Assert
        suggestion.Should().Be(new BankCategorySuggestion(1, "Groceries"));
        await _classifier.Received(1).ClassifyAsync(
            Arg.Is<CategoryClassificationRequest>(r =>
                r.Counterparty == "Fora" && r.Purpose == "Card payment" && r.Mcc == 5411 && r.Outgoing
                && r.Categories.SequenceEqual(new[] { "Groceries", "Cafes" })),
            Arg.Any<CancellationToken>());
        await _cache.Received(1).SetAsync(Arg.Is<string>(k => k.StartsWith("deed:ai-category:", StringComparison.Ordinal)), "Groceries", TimeSpan.FromDays(30), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task SuggestAsync_ClassifierSaysNone_ReturnsNothingAndRemembersTheMiss()
    {
        // Arrange
        _classifier.ClassifyAsync(Arg.Any<CategoryClassificationRequest>(), Arg.Any<CancellationToken>()).Returns((string?)null);
        var sut = Create();

        // Act
        var suggestion = await sut.SuggestAsync(Row(), CancellationToken.None);

        // Assert
        suggestion.Should().BeNull();
        await _cache.Received(1).SetAsync(Arg.Any<string>(), string.Empty, TimeSpan.FromDays(1), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task SuggestAsync_AnswerCachedBefore_DoesNotCallTheClassifier()
    {
        // Arrange
        _cache.GetAsync<string>(Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns("Cafes");
        var sut = Create();

        // Act
        var suggestion = await sut.SuggestAsync(Row(), CancellationToken.None);

        // Assert
        suggestion.Should().Be(new BankCategorySuggestion(2, "Cafes"));
        await _classifier.DidNotReceive().ClassifyAsync(Arg.Any<CategoryClassificationRequest>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task SuggestAsync_CachedMiss_ReturnsNothingWithoutACall()
    {
        // Arrange
        _cache.GetAsync<string>(Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns(string.Empty);
        var sut = Create();

        // Act
        var suggestion = await sut.SuggestAsync(Row(), CancellationToken.None);

        // Assert
        suggestion.Should().BeNull();
        await _classifier.DidNotReceive().ClassifyAsync(Arg.Any<CategoryClassificationRequest>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task SuggestAsync_CachedCategoryThatNoLongerExists_ReturnsNothing()
    {
        // Arrange
        _cache.GetAsync<string>(Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns("Deleted category");
        var sut = Create();

        // Act
        var suggestion = await sut.SuggestAsync(Row(), CancellationToken.None);

        // Assert
        suggestion.Should().BeNull();
    }

    [Fact]
    public async Task SuggestAsync_UserHasNotOptedIn_NeverCallsTheClassifier()
    {
        // Arrange
        _settings.GetAsync("owner", Arg.Any<CancellationToken>()).Returns(new DomainUserSettings { AiCategorySuggestionsEnabled = false });
        var sut = Create();

        // Act
        var suggestion = await sut.SuggestAsync(Row(), CancellationToken.None);

        // Assert
        suggestion.Should().BeNull();
        await _classifier.DidNotReceive().ClassifyAsync(Arg.Any<CategoryClassificationRequest>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task SuggestAsync_UserWithoutSettings_IsTreatedAsNotOptedIn()
    {
        // Arrange
        _settings.GetAsync("owner", Arg.Any<CancellationToken>()).Returns((DomainUserSettings?)null);
        var sut = Create();

        // Act
        var suggestion = await sut.SuggestAsync(Row(), CancellationToken.None);

        // Assert
        suggestion.Should().BeNull();
    }

    [Theory]
    [InlineData(false, "key")]
    [InlineData(true, "")]
    [InlineData(true, null)]
    public async Task SuggestAsync_FeatureOffOrWithoutAKey_NeverAsksAnything(
        bool enabled,
        string? apiKey)
    {
        // Arrange
        var sut = Create(enabled, apiKey);

        // Act
        var suggestion = await sut.SuggestAsync(Row(), CancellationToken.None);

        // Assert
        suggestion.Should().BeNull();
        await _settings.DidNotReceive().GetAsync(Arg.Any<string>(), Arg.Any<CancellationToken>());
        await _classifier.DidNotReceive().ClassifyAsync(Arg.Any<CategoryClassificationRequest>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task SuggestAsync_PersonToPersonTransfer_IsNeverSentOut()
    {
        // Arrange
        var row = Row();
        row.Type = BankTransactionType.Transfer;
        var sut = Create();

        // Act
        var suggestion = await sut.SuggestAsync(row, CancellationToken.None);

        // Assert
        suggestion.Should().BeNull();
        await _classifier.DidNotReceive().ClassifyAsync(Arg.Any<CategoryClassificationRequest>(), Arg.Any<CancellationToken>());
    }

    [Theory]
    [InlineData(null)]
    [InlineData("   ")]
    public async Task SuggestAsync_RowWithoutACounterparty_IsNotSentOut(string? counterparty)
    {
        // Arrange
        var row = Row();
        row.Counterparty = counterparty;
        var sut = Create();

        // Act
        var suggestion = await sut.SuggestAsync(row, CancellationToken.None);

        // Assert
        suggestion.Should().BeNull();
        await _classifier.DidNotReceive().ClassifyAsync(Arg.Any<CategoryClassificationRequest>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task SuggestAsync_MoreRowsThanTheBudget_StopsCallingAndKeepsCachedAnswers()
    {
        // Arrange
        var sut = Create(maxCalls: 2);
        var rows = Enumerable.Range(0, 4).Select(i => Row($"Shop {i}")).ToList();

        // Act
        var suggestions = new List<BankCategorySuggestion?>();

        foreach (var row in rows)
        {
            suggestions.Add(await sut.SuggestAsync(row, CancellationToken.None));
        }

        // Assert
        suggestions.Select(s => s is not null).Should().Equal(true, true, false, false);
        await _classifier.Received(2).ClassifyAsync(Arg.Any<CategoryClassificationRequest>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task SuggestAsync_ClassifierFails_ReturnsNothingAndDoesNotCacheTheFailure()
    {
        // Arrange
        _classifier
            .ClassifyAsync(Arg.Any<CategoryClassificationRequest>(), Arg.Any<CancellationToken>())
            .Returns<Task<string?>>(_ => throw new HttpRequestException("503"));
        var sut = Create();

        // Act
        var suggestion = await sut.SuggestAsync(Row(), CancellationToken.None);

        // Assert
        suggestion.Should().BeNull();
        await _cache.DidNotReceive().SetAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<TimeSpan>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task SuggestAsync_SeveralRowsOfOneUser_LoadTheOptInOnce()
    {
        // Arrange
        var sut = Create();

        // Act
        await sut.SuggestAsync(Row("A"), CancellationToken.None);
        await sut.SuggestAsync(Row("B"), CancellationToken.None);

        // Assert
        await _settings.Received(1).GetAsync("owner", Arg.Any<CancellationToken>());
    }

    private AiCategorySuggestion Create(
        bool enabled = true,
        string? apiKey = "key",
        int maxCalls = 5)
        => new(
            Options.Create(new AnthropicSettings
            {
                Enabled = enabled,
                ApiKey = apiKey,
                BaseUrl = "https://api.example.test",
                Model = "model",
                TimeoutSeconds = 5,
                MaxCallsPerRequest = maxCalls
            }),
            _settings,
            _classifier,
            _categories,
            _cache);

    private static BankNotification Row(string counterparty = "Fora")
        => new()
        {
            Kind = BankNotificationKind.Transaction,
            Direction = BankTransactionDirection.Outgoing,
            Type = BankTransactionType.Payment,
            Counterparty = counterparty,
            Purpose = "Card payment",
            Mcc = 5411,
            Amount = 100m,
            Currency = "UAH",
            ExternalId = $"tx-{counterparty}",
            ImportStatus = BankImportStatus.Pending,
            CreatedBy = "owner"
        };
}
