using Deed.Application.BankNotifications.Import;
using Deed.Application.Categories.Response;
using Deed.Domain.Enums;
using FluentAssertions;

namespace Deed.Tests.Unit.BankNotifications;

public sealed class BankCategoryResolverTests
{
    private static readonly IReadOnlyList<CategoryResponse> Seed =
    [
        Expense(1, "Groceries"),
        Expense(2, "Utilities"),
        Expense(3, "Housing"),
        Expense(4, "Car"),
        Expense(5, "Healthcare"),
        Expense(6, "Entertainment"),
        Expense(7, "Education"),
        Expense(8, "Clothing"),
        Expense(9, "Travel"),
        Expense(10, "Gifts"),
        Expense(11, "Donate"),
        Income(12, "Salary"),
        Income(13, "Gifts"),
        Income(14, "Cashback"),
        Income(15, "Sales")
    ];

    [Theory]
    [InlineData(5411, 1)]
    [InlineData(5499, 1)]
    [InlineData(5300, 1)]
    [InlineData(5812, 6)]
    [InlineData(5814, 6)]
    [InlineData(4111, 4)]
    [InlineData(4121, 4)]
    [InlineData(5541, 4)]
    [InlineData(5542, 4)]
    [InlineData(7538, 4)]
    [InlineData(4900, 2)]
    [InlineData(4814, 2)]
    [InlineData(4899, 2)]
    [InlineData(5912, 5)]
    [InlineData(8011, 5)]
    [InlineData(8099, 5)]
    [InlineData(7832, 6)]
    [InlineData(7841, 6)]
    [InlineData(7922, 6)]
    [InlineData(5611, 8)]
    [InlineData(5699, 8)]
    [InlineData(8211, 7)]
    [InlineData(8299, 7)]
    [InlineData(3000, 9)]
    [InlineData(3999, 9)]
    [InlineData(7011, 9)]
    [InlineData(4511, 9)]
    [InlineData(5947, 10)]
    [InlineData(8398, 11)]
    [InlineData(6513, 3)]
    [InlineData(5712, 3)]
    public void Resolve_OutgoingMcc_ReturnsTheMatchingSeededCategory(
        int mcc,
        int expectedId)
    {
        // Arrange
        // Act
        var result = BankCategoryResolver.Resolve(BankTransactionDirection.Outgoing, mcc, null, null, Seed);

        // Assert
        result.Should().NotBeNull();
        result!.Id.Should().Be(expectedId);
    }

    [Theory]
    [InlineData(4829)]
    [InlineData(6012)]
    [InlineData(9999)]
    [InlineData(0)]
    public void Resolve_OutgoingUnknownMcc_ReturnsNull(int mcc)
    {
        // Arrange
        // Act
        var result = BankCategoryResolver.Resolve(BankTransactionDirection.Outgoing, mcc, "Somebody", "Thanks", Seed);

        // Assert
        result.Should().BeNull();
    }

    [Theory]
    [InlineData("SILPO", 1)]
    [InlineData("Сільпо №123", 1)]
    [InlineData("ATB-Market", 1)]
    [InlineData("АТБ", 1)]
    [InlineData("NOVUS Kyiv", 1)]
    [InlineData("Аптека Доброго Дня", 5)]
    [InlineData("Подорожник", 5)]
    [InlineData("Клініка Добробут", 5)]
    [InlineData("WOG 123", 4)]
    [InlineData("OKKO", 4)]
    [InlineData("Автомийка", 4)]
    [InlineData("Uber", 4)]
    [InlineData("Bolt", 4)]
    [InlineData("Uklon", 4)]
    [InlineData("Київстар", 2)]
    [InlineData("Оплата за газ", 2)]
    [InlineData("Комунальні послуги", 2)]
    [InlineData("Київводоканал", 2)]
    [InlineData("ДТЕК", 2)]
    [InlineData("Оренда квартири", 3)]
    [InlineData("IKEA", 3)]
    [InlineData("Netflix", 6)]
    [InlineData("Кінотеатр Multiplex", 6)]
    [InlineData("Steam", 6)]
    [InlineData("McDonald's", 6)]
    [InlineData("Udemy", 7)]
    [InlineData("Zara", 8)]
    [InlineData("LC Waikiki", 8)]
    [InlineData("Booking.com", 9)]
    [InlineData("Укрзалізниця", 9)]
    [InlineData("Квіти", 10)]
    [InlineData("Благодійний внесок", 11)]
    [InlineData("Повернись живим", 11)]
    public void Resolve_OutgoingCounterpartyKeyword_ReturnsTheMatchingSeededCategory(
        string counterparty,
        int expectedId)
    {
        // Arrange
        // Act
        var result = BankCategoryResolver.Resolve(BankTransactionDirection.Outgoing, null, counterparty, null, Seed);

        // Assert
        result.Should().NotBeNull();
        result!.Id.Should().Be(expectedId);
    }

    [Fact]
    public void Resolve_KeywordInPurpose_IsMatchedToo()
    {
        // Arrange
        // Act
        var result = BankCategoryResolver.Resolve(BankTransactionDirection.Outgoing, null, "Іван П.", "Оплата за світло", Seed);

        // Assert
        result.Should().NotBeNull();
        result!.Name.Should().Be("Utilities");
    }

    [Fact]
    public void Resolve_MccAndKeywordDisagree_PrefersTheMcc()
    {
        // Arrange
        // Act
        var result = BankCategoryResolver.Resolve(BankTransactionDirection.Outgoing, 5411, "Uber shop", null, Seed);

        // Assert
        result!.Name.Should().Be("Groceries");
    }

    [Fact]
    public void Resolve_MccWithoutAMatchingCategory_FallsBackToKeywords()
    {
        // Arrange
        var categories = new[] { Expense(1, "Groceries"), Expense(2, "Utilities") };

        // Act
        var result = BankCategoryResolver.Resolve(BankTransactionDirection.Outgoing, 5912, "Київстар", null, categories);

        // Assert
        result!.Name.Should().Be("Utilities");
    }

    [Theory]
    [InlineData("ТОВ Ромашка", "Заробітна плата за листопад", 12)]
    [InlineData("Employer", "Salary November", 12)]
    [InlineData("Аванс", null, 12)]
    [InlineData("Monobank", "Кешбек за покупки", 14)]
    [InlineData("Bank", "Cashback 2%", 14)]
    [InlineData("Марія", "Подарунок на день народження", 13)]
    [InlineData("OLX", null, 15)]
    public void Resolve_IncomingKeyword_ReturnsTheIncomeCategory(
        string counterparty,
        string? purpose,
        int expectedId)
    {
        // Arrange
        // Act
        var result = BankCategoryResolver.Resolve(BankTransactionDirection.Incoming, null, counterparty, purpose, Seed);

        // Assert
        result.Should().NotBeNull();
        result!.Id.Should().Be(expectedId);
    }

    [Fact]
    public void Resolve_IncomingIgnoresMcc()
    {
        // Arrange
        // Act
        var result = BankCategoryResolver.Resolve(BankTransactionDirection.Incoming, 5411, "John", "Rent share", Seed);

        // Assert
        result.Should().BeNull();
    }

    [Fact]
    public void Resolve_OutgoingNeverReturnsAnIncomeCategory()
    {
        // Arrange
        var categories = new[] { Income(12, "Salary"), Income(13, "Gifts") };

        // Act
        var result = BankCategoryResolver.Resolve(BankTransactionDirection.Outgoing, 5947, "Gift shop", null, categories);

        // Assert
        result.Should().BeNull();
    }

    [Fact]
    public void Resolve_SameNameInBothTypes_PicksTheOneOfTheDirection()
    {
        // Arrange
        // Act
        var expense = BankCategoryResolver.Resolve(BankTransactionDirection.Outgoing, null, "Подарунок", null, Seed);
        var income = BankCategoryResolver.Resolve(BankTransactionDirection.Incoming, null, "Подарунок", null, Seed);

        // Assert
        expense!.Id.Should().Be(10);
        income!.Id.Should().Be(13);
    }

    [Fact]
    public void Resolve_DeletedCategory_IsSkipped()
    {
        // Arrange
        var categories = new[] { Expense(1, "Groceries") with { IsDeleted = true } };

        // Act
        var result = BankCategoryResolver.Resolve(BankTransactionDirection.Outgoing, 5411, "Silpo", null, categories);

        // Assert
        result.Should().BeNull();
    }

    [Theory]
    [InlineData("Продукти", 5411)]
    [InlineData("продукти харчування", 5411)]
    [InlineData("Комунальні платежі", 4900)]
    [InlineData("Авто", 5542)]
    [InlineData("Автомобіль", 5542)]
    [InlineData("Здоров'я", 5912)]
    [InlineData("Розваги", 7832)]
    [InlineData("Одяг", 5651)]
    [InlineData("Подорожі", 7011)]
    [InlineData("GROCERIES", 5411)]
    public void Resolve_UkrainianOrDifferentlyCasedNames_AreMatched(
        string name,
        int mcc)
    {
        // Arrange
        var categories = new[] { Expense(77, name) };

        // Act
        var result = BankCategoryResolver.Resolve(BankTransactionDirection.Outgoing, mcc, null, null, categories);

        // Assert
        result.Should().NotBeNull();
        result!.Id.Should().Be(77);
        result.Name.Should().Be(name);
    }

    [Fact]
    public void Resolve_RestaurantWithoutFoodCategory_FallsBackToEntertainment()
    {
        // Arrange
        // Act
        var result = BankCategoryResolver.Resolve(BankTransactionDirection.Outgoing, 5812, "Cafe", null, Seed);

        // Assert
        result!.Name.Should().Be("Entertainment");
    }

    [Fact]
    public void Resolve_RestaurantWithRestaurantsCategory_PrefersIt()
    {
        // Arrange
        var categories = new List<CategoryResponse>(Seed) { Expense(50, "Restaurants & Cafes") };

        // Act
        var result = BankCategoryResolver.Resolve(BankTransactionDirection.Outgoing, 5812, "Cafe", null, categories);

        // Assert
        result!.Id.Should().Be(50);
    }

    [Fact]
    public void Resolve_FuelWithFuelCategory_PrefersItOverCar()
    {
        // Arrange
        var categories = new List<CategoryResponse>(Seed) { Expense(51, "Fuel") };

        // Act
        var result = BankCategoryResolver.Resolve(BankTransactionDirection.Outgoing, 5541, "WOG", null, categories);

        // Assert
        result!.Id.Should().Be(51);
    }

    [Fact]
    public void Resolve_ShortAliasDoesNotMatchInsideAnotherWord()
    {
        // Arrange
        var categories = new[] { Expense(1, "Carpets"), Expense(2, "Parent support") };

        // Act
        var result = BankCategoryResolver.Resolve(BankTransactionDirection.Outgoing, 4784, "Toll", null, categories);

        // Assert
        result.Should().BeNull();
    }

    [Theory]
    [InlineData("Satbir Shop")]
    [InlineData("Bolton Hotel Chain Ltd")]
    [InlineData("Random merchant")]
    [InlineData("")]
    public void Resolve_NoSignal_ReturnsNull(string counterparty)
    {
        // Arrange
        var categories = new[] { Expense(1, "Groceries"), Expense(2, "Car") };

        // Act
        var result = BankCategoryResolver.Resolve(BankTransactionDirection.Outgoing, null, counterparty, null, categories);

        // Assert
        result.Should().BeNull();
    }

    [Fact]
    public void Resolve_DirectionNone_ReturnsNull()
    {
        // Arrange
        // Act
        var result = BankCategoryResolver.Resolve(BankTransactionDirection.None, 5411, "Silpo", null, Seed);

        // Assert
        result.Should().BeNull();
    }

    [Fact]
    public void Resolve_NoCategories_ReturnsNull()
    {
        // Arrange
        // Act
        var result = BankCategoryResolver.Resolve(BankTransactionDirection.Outgoing, 5411, "Silpo", null, []);

        // Assert
        result.Should().BeNull();
    }

    [Theory]
    [InlineData("  Hello,  World-2! ", " hello world 2 ")]
    [InlineData("McDonald's", " mcdonald s ")]
    [InlineData("", "")]
    [InlineData(null, "")]
    public void Normalize_LowercasesAndCollapsesSeparators(
        string? text,
        string expected)
    {
        // Arrange
        // Act
        var result = BankCategoryResolver.Normalize(text);

        // Assert
        result.Should().Be(expected);
    }

    [Theory]
    [InlineData(BankTransactionDirection.Outgoing, 16, "Other")]
    [InlineData(BankTransactionDirection.Incoming, 17, "Other income")]
    public void ResolveFallback_PicksTheOtherCategoryOfTheMatchingType(
        BankTransactionDirection direction,
        int expectedId,
        string expectedName)
    {
        // Arrange
        IReadOnlyList<CategoryResponse> categories = [.. Seed, Expense(16, "Other"), Income(17, "Other income")];

        // Act
        var result = BankCategoryResolver.ResolveFallback(direction, categories);

        // Assert
        result.Should().Be(new BankCategorySuggestion(expectedId, expectedName));
    }

    [Fact]
    public void ResolveFallback_NoOtherCategoryExists_ReturnsNull()
    {
        // Arrange

        // Act
        var outgoing = BankCategoryResolver.ResolveFallback(BankTransactionDirection.Outgoing, Seed);
        var incoming = BankCategoryResolver.ResolveFallback(BankTransactionDirection.Incoming, Seed);

        // Assert
        outgoing.Should().BeNull();
        incoming.Should().BeNull();
    }

    [Fact]
    public void ResolveFallback_DeletedOtherCategory_IsIgnored()
    {
        // Arrange
        IReadOnlyList<CategoryResponse> categories = [.. Seed, new CategoryResponse(16, "Other", CategoryType.Expenses, 0m, true, null, null)];

        // Act
        var result = BankCategoryResolver.ResolveFallback(BankTransactionDirection.Outgoing, categories);

        // Assert
        result.Should().BeNull();
    }

    [Fact]
    public void ResolveFallback_NoDirection_ReturnsNull()
    {
        // Arrange
        IReadOnlyList<CategoryResponse> categories = [Expense(16, "Other"), Income(17, "Other income")];

        // Act
        var result = BankCategoryResolver.ResolveFallback(BankTransactionDirection.None, categories);

        // Assert
        result.Should().BeNull();
    }

    [Fact]
    public void Resolve_NothingMatches_DoesNotUseTheOtherCategory()
    {
        // Arrange
        IReadOnlyList<CategoryResponse> categories = [.. Seed, Expense(16, "Other"), Income(17, "Other income")];

        // Act
        var result = BankCategoryResolver.Resolve(BankTransactionDirection.Incoming, null, "Ivan P.", "thanks", categories);

        // Assert
        result.Should().BeNull("the fallback is a separate, lower-priority step so a connection default can win");
    }

    [Theory]
    [InlineData("Subscriptions", "Netflix", null)]
    [InlineData("Subscriptions", "Spotify", null)]
    [InlineData("Subscriptions", "Apple.com/bill", null)]
    [InlineData("Subscriptions", "OpenAI", null)]
    [InlineData("Subscriptions", "Some shop", 5968)]
    [InlineData("Insurance", "Страхова компанія", null)]
    [InlineData("Insurance", "Insurance payment", null)]
    [InlineData("Insurance", "Some company", 6300)]
    [InlineData("Insurance", "Some company", 6399)]
    [InlineData("Pets", "Ветеринарна клініка", null)]
    [InlineData("Pets", "Зоомагазин Лапа", null)]
    [InlineData("Pets", "Some shop", 5995)]
    [InlineData("Pets", "Some clinic", 742)]
    public void Resolve_NewDefaultExpenseCategory_IsPreferredWhenItExists(
        string categoryName,
        string counterparty,
        int? mcc)
    {
        // Arrange
        var categories = new List<CategoryResponse>(Seed) { Expense(60, categoryName) };

        // Act
        var result = BankCategoryResolver.Resolve(BankTransactionDirection.Outgoing, mcc, counterparty, null, categories);

        // Assert
        result.Should().NotBeNull();
        result!.Id.Should().Be(60);
        result.Name.Should().Be(categoryName);
    }

    [Theory]
    [InlineData("Netflix", null, 6)]
    [InlineData("Spotify", null, 6)]
    [InlineData("Страхова компанія", null, null)]
    [InlineData("Some company", 6300, null)]
    [InlineData("Ветеринарна клініка", null, 5)]
    [InlineData("Some shop", 5995, null)]
    public void Resolve_NewDefaultExpenseCategoryMissing_FallsBackOrReturnsNull(
        string counterparty,
        int? mcc,
        int? expectedId)
    {
        // Arrange
        // Act
        var result = BankCategoryResolver.Resolve(BankTransactionDirection.Outgoing, mcc, counterparty, null, Seed);

        // Assert
        var id = result?.Id;
        id.Should().Be(expectedId);
    }

    [Theory]
    [InlineData("Interest", "Банк", "Відсотки на залишок")]
    [InlineData("Interest", "Bank", "Interest for November")]
    [InlineData("Freelance", "Upwork", null)]
    [InlineData("Freelance", "Client", "Freelance project")]
    [InlineData("Freelance", "Fiverr", null)]
    [InlineData("Refunds", "Shop", "Повернення коштів")]
    [InlineData("Refunds", "Shop", "Refund for order")]
    [InlineData("Refunds", "Shop", "Відшкодування витрат")]
    public void Resolve_NewDefaultIncomeCategory_IsPreferredWhenItExists(
        string categoryName,
        string counterparty,
        string? purpose)
    {
        // Arrange
        var categories = new List<CategoryResponse>(Seed) { Income(61, categoryName) };

        // Act
        var result = BankCategoryResolver.Resolve(BankTransactionDirection.Incoming, null, counterparty, purpose, categories);

        // Assert
        result.Should().NotBeNull();
        result!.Id.Should().Be(61);
        result.Name.Should().Be(categoryName);
    }

    [Theory]
    [InlineData("Банк", "Відсотки на залишок")]
    [InlineData("Upwork", null)]
    [InlineData("Shop", "Повернення коштів")]
    public void Resolve_NewDefaultIncomeCategoryMissing_ReturnsNull(
        string counterparty,
        string? purpose)
    {
        // Arrange
        // Act
        var result = BankCategoryResolver.Resolve(BankTransactionDirection.Incoming, null, counterparty, purpose, Seed);

        // Assert
        result.Should().BeNull();
    }

    [Fact]
    public void Resolve_NewDefaultIncomeCategory_IsNeverReturnedForAnOutgoingRow()
    {
        // Arrange
        var categories = new List<CategoryResponse>(Seed) { Income(61, "Refunds"), Income(62, "Interest") };

        // Act
        var result = BankCategoryResolver.Resolve(BankTransactionDirection.Outgoing, null, "Refund interest", null, categories);

        // Assert
        result.Should().BeNull();
    }

    private static CategoryResponse Expense(
        int id,
        string name)
        => new(id, name, CategoryType.Expenses, 0m, false, null, null);

    private static CategoryResponse Income(
        int id,
        string name)
        => new(id, name, CategoryType.Incomes, 0m, false, null, null);
}
