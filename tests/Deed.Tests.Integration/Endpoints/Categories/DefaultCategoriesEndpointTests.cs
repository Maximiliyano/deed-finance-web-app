using System.Net.Http.Json;
using System.Text.Json;
using System.Text.RegularExpressions;
using Deed.Domain.Enums;
using Deed.Tests.Integration.Infrastructure;
using FluentAssertions;

namespace Deed.Tests.Integration.Endpoints.Categories;

public sealed partial class DefaultCategoriesEndpointTests(DeedApiFactory factory)
    : IntegrationTest(factory, "api/categories")
{
    [Theory]
    [InlineData("Restaurants", CategoryType.Expenses, "fa-utensils")]
    [InlineData("Transport", CategoryType.Expenses, "fa-bus")]
    [InlineData("Beauty", CategoryType.Expenses, "fa-spa")]
    [InlineData("Subscriptions", CategoryType.Expenses, "fa-repeat")]
    [InlineData("Insurance", CategoryType.Expenses, "fa-shield-halved")]
    [InlineData("Pets", CategoryType.Expenses, "fa-paw")]
    [InlineData("Freelance", CategoryType.Incomes, "fa-laptop")]
    [InlineData("Interest", CategoryType.Incomes, "fa-piggy-bank")]
    [InlineData("Refunds", CategoryType.Incomes, "fa-rotate-left")]
    [InlineData("Groceries", CategoryType.Expenses, "fa-cart-shopping")]
    [InlineData("Salary", CategoryType.Incomes, "fa-briefcase")]
    public async Task DefaultCategory_ExistsOnceWithItsIconAndAColor(
        string name,
        CategoryType type,
        string icon)
    {
        // Arrange
        // Act
        List<JsonElement> categories = await GetCategoriesAsync();

        // Assert
        JsonElement category = categories.Should().ContainSingle(c => NameOf(c) == name && TypeOf(c) == type).Subject;
        category.GetProperty("icon").GetString().Should().Be(icon);
        category.GetProperty("color").GetString().Should().MatchRegex(HexColor());
    }

    private static string NameOf(JsonElement category) => category.GetProperty("name").GetString()!;

    private static CategoryType TypeOf(JsonElement category)
    {
        JsonElement type = category.GetProperty("type");

        return type.ValueKind == JsonValueKind.Number
            ? (CategoryType)type.GetInt32()
            : Enum.Parse<CategoryType>(type.GetString()!, true);
    }

    private async Task<List<JsonElement>> GetCategoriesAsync() =>
        await Client.GetFromJsonAsync<List<JsonElement>>("/api/categories") ?? [];

    [GeneratedRegex("^#[0-9A-Fa-f]{6}$")]
    private static partial Regex HexColor();
}
