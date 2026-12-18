using Deed.Infrastructure.Persistence.Postgres;
using FluentAssertions;

namespace Deed.Tests.Unit.Infrastructure.Postgres;

public sealed class PostgresIndexFilterTests
{
    private static readonly IReadOnlySet<string> BooleanColumns = new HashSet<string> { "IsDeleted", "RepeatMonthly" };

    [Theory]
    [InlineData("[IsDeleted] = 0", "\"IsDeleted\" = false")]
    [InlineData("[RepeatMonthly] = 1 AND [IsDeleted] = 0", "\"RepeatMonthly\" = true AND \"IsDeleted\" = false")]
    [InlineData("[WebhookKey] IS NOT NULL AND [IsDeleted] = 0", "\"WebhookKey\" IS NOT NULL AND \"IsDeleted\" = false")]
    [InlineData("[BankExternalId] IS NOT NULL", "\"BankExternalId\" IS NOT NULL")]
    [InlineData("[GoalId] IS NOT NULL AND [IsDeleted] = 0", "\"GoalId\" IS NOT NULL AND \"IsDeleted\" = false")]
    public void Rewrite_ConvertsSqlServerSyntaxToPostgres(
        string filter,
        string expected)
    {
        // Arrange

        // Act
        var result = PostgresIndexFilter.Rewrite(filter, BooleanColumns);

        // Assert
        result.Should().Be(expected);
    }

    [Fact]
    public void Rewrite_KeepsAlreadyRewrittenFilterUnchanged()
    {
        // Arrange
        const string filter = "\"IsDeleted\" = false";

        // Act
        var result = PostgresIndexFilter.Rewrite(filter, BooleanColumns);

        // Assert
        result.Should().Be(filter);
    }

    [Fact]
    public void Rewrite_LeavesNumericComparisonOfNonBooleanColumnUnchanged()
    {
        // Arrange
        const string filter = "[Kind] = 1 AND [IsDeleted] = 0";

        // Act
        var result = PostgresIndexFilter.Rewrite(filter, BooleanColumns);

        // Assert
        result.Should().Be("\"Kind\" = 1 AND \"IsDeleted\" = false");
    }
}
