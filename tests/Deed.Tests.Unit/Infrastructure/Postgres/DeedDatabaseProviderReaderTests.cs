using Deed.Infrastructure.Persistence;
using Deed.Infrastructure.Persistence.Constants;
using FluentAssertions;
using Microsoft.Extensions.Configuration;

namespace Deed.Tests.Unit.Infrastructure.Postgres;

public sealed class DeedDatabaseProviderReaderTests
{
    [Theory]
    [InlineData("SqlServer", DatabaseProvider.SqlServer)]
    [InlineData("PostgreSql", DatabaseProvider.PostgreSql)]
    [InlineData("postgresql", DatabaseProvider.PostgreSql)]
    public void Read_ParsesTheConfiguredProvider(
        string value,
        DatabaseProvider expected)
    {
        // Arrange
        var configuration = Build(value);

        // Act
        var provider = DeedDatabaseProviderReader.Read(configuration);

        // Assert
        provider.Should().Be(expected);
    }

    [Theory]
    [InlineData("")]
    [InlineData("MySql")]
    [InlineData(null)]
    public void Read_ThrowsForMissingOrUnknownProvider(string? value)
    {
        // Arrange
        var configuration = Build(value);

        // Act
        var act = () => DeedDatabaseProviderReader.Read(configuration);

        // Assert
        act.Should().Throw<InvalidOperationException>().WithMessage("*DatabaseProvider*");
    }

    [Fact]
    public void AppSettingsFile_DeclaresTheDatabaseProviderKeyAndLeavesTheValueToTheEnvironment()
    {
        // Arrange
        var configuration = new ConfigurationBuilder()
            .SetBasePath(AppContext.BaseDirectory)
            .AddJsonFile("appsettings.json", optional: false)
            .Build();

        // Act
        var section = configuration.GetSection("DatabaseProvider");

        // Assert
        section.Exists().Should().BeTrue();
        section.Value.Should().BeEmpty();
    }

    private static IConfiguration Build(string? value)
        => new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { ["DatabaseProvider"] = value })
            .Build();
}
