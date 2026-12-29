using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Deed.Tests.Integration.Infrastructure;
using FluentAssertions;

namespace Deed.Tests.Integration.Endpoints.Categories;

public sealed class CategoriesEndpointTests(DeedApiFactory factory) : IntegrationTest(factory, "api/categories")
{
    private async Task<int> CreateCategoryAsync(int type = 1)
    {
        HttpResponseMessage response = await Client.PostAsJsonAsync("/api/categories", new
        {
            name = $"Cat_{Guid.NewGuid().ToString("N")[..8]}",
            type
        });
        response.EnsureSuccessStatusCode();
        return await response.Content.ReadFromJsonAsync<int>();
    }

    [Fact]
    public async Task CreateCategory_ReturnsId()
    {
        int id = await CreateCategoryAsync();

        id.Should().BeGreaterThan(0);
    }

    [Fact]
    public async Task GetAllCategories_ReturnsResults()
    {
        await CreateCategoryAsync();

        HttpResponseMessage response = await Client.GetAsync("/api/categories");

        response.StatusCode.Should().BeOneOf(HttpStatusCode.OK, HttpStatusCode.NoContent);
    }

    [Fact]
    public async Task DeleteCategory_ReturnsSuccess()
    {
        int id = await CreateCategoryAsync();

        HttpResponseMessage response = await Client.DeleteAsync($"/api/categories/{id}");

        response.StatusCode.Should().BeOneOf(HttpStatusCode.OK, HttpStatusCode.NoContent);
    }

    [Fact]
    public async Task UpdateRange_ColorAndIconOfSeededGifts_IsSavedEvenThoughBothTypesShareTheName()
    {
        // Arrange
        var gifts = (await GetCategoriesAsync()).Where(c => c.GetProperty("name").GetString() == "Gifts").ToList();
        gifts.Should().HaveCount(2, "the seed holds a Gifts category for expenses and one for incomes");
        var expenseGifts = gifts[0];

        // Act
        HttpResponseMessage response = await UpdateRangeAsync(Update(expenseGifts, icon: "fa-gift", color: "#ef4444"));

        // Assert
        response.IsSuccessStatusCode.Should().BeTrue();
        var reloaded = (await GetCategoriesAsync()).Single(c => c.GetProperty("id").GetInt32() == expenseGifts.GetProperty("id").GetInt32());
        reloaded.GetProperty("icon").GetString().Should().Be("fa-gift");
        reloaded.GetProperty("color").GetString().Should().Be("#EF4444", "the API stores colours upper-case");
        reloaded.GetProperty("name").GetString().Should().Be("Gifts");
    }

    [Fact]
    public async Task UpdateRange_RenameIntoExistingNameOfTheSameType_IsRejectedAndNothingChanges()
    {
        // Arrange
        int firstId = await CreateCategoryAsync();
        int secondId = await CreateCategoryAsync();
        var categories = await GetCategoriesAsync();
        var first = categories.Single(c => c.GetProperty("id").GetInt32() == firstId);
        var second = categories.Single(c => c.GetProperty("id").GetInt32() == secondId);

        // Act
        HttpResponseMessage response = await UpdateRangeAsync(Update(second, name: first.GetProperty("name").GetString()!));

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        var reloaded = (await GetCategoriesAsync()).Single(c => c.GetProperty("id").GetInt32() == secondId);
        reloaded.GetProperty("name").GetString().Should().Be(second.GetProperty("name").GetString());
    }

    [Fact]
    public async Task UpdateRange_TwoCategoriesRenamedToTheSameName_IsRejectedAndNothingChanges()
    {
        // Arrange
        int firstId = await CreateCategoryAsync();
        int secondId = await CreateCategoryAsync();
        var categories = await GetCategoriesAsync();
        var first = categories.Single(c => c.GetProperty("id").GetInt32() == firstId);
        var second = categories.Single(c => c.GetProperty("id").GetInt32() == secondId);
        string shared = $"Same_{Guid.NewGuid().ToString("N")[..8]}";

        // Act
        HttpResponseMessage response = await UpdateRangeAsync(Update(first, name: shared), Update(second, name: shared));

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        var reloaded = await GetCategoriesAsync();
        reloaded.Should().NotContain(c => c.GetProperty("name").GetString() == shared);
    }

    [Fact]
    public async Task UpdateRange_NameOfAnotherTypeIsAllowedAndPersisted()
    {
        // Arrange
        int expenseId = await CreateCategoryAsync(type: 1);
        int incomeId = await CreateCategoryAsync(type: 2);
        var categories = await GetCategoriesAsync();
        var expense = categories.Single(c => c.GetProperty("id").GetInt32() == expenseId);
        var income = categories.Single(c => c.GetProperty("id").GetInt32() == incomeId);

        // Act
        HttpResponseMessage response = await UpdateRangeAsync(Update(income, name: expense.GetProperty("name").GetString()!));

        // Assert
        response.IsSuccessStatusCode.Should().BeTrue();
        var reloaded = (await GetCategoriesAsync()).Single(c => c.GetProperty("id").GetInt32() == incomeId);
        reloaded.GetProperty("name").GetString().Should().Be(expense.GetProperty("name").GetString());
    }

    private async Task<List<JsonElement>> GetCategoriesAsync() =>
        await Client.GetFromJsonAsync<List<JsonElement>>("/api/categories") ?? [];

    private Task<HttpResponseMessage> UpdateRangeAsync(params object[] requests) =>
        Client.PutAsJsonAsync("/api/categories/updateRange", requests);

    private static Dictionary<string, object?> Update(
        JsonElement category,
        string? name = null,
        string? icon = null,
        string? color = null) => new()
        {
            ["id"] = category.GetProperty("id").GetInt32(),
            ["name"] = name ?? category.GetProperty("name").GetString(),
            ["type"] = category.GetProperty("type"),
            ["monthlyLimit"] = category.GetProperty("monthlyLimit"),
            ["icon"] = icon ?? (category.TryGetProperty("icon", out var currentIcon) ? currentIcon.GetString() : null),
            ["color"] = color ?? (category.TryGetProperty("color", out var currentColor) ? currentColor.GetString() : null)
        };
}
