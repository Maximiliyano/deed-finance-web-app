using Deed.Domain.Entities;
using Deed.Infrastructure.Persistence;
using Deed.Infrastructure.Persistence.Postgres;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata;

namespace Deed.Tests.Unit.Infrastructure.Postgres;

public sealed class PostgresModelTests
{
    private const string FakeConnection = "Host=localhost; Database=model_only; Username=postgres; Password=none";

    [Fact]
    public void Model_UsesNativePostgresIndexFilters()
    {
        // Arrange
        var model = BuildModel();

        // Act
        var filters = model.GetEntityTypes()
            .SelectMany(e => e.GetIndexes())
            .Select(i => i.GetFilter())
            .Where(f => f is not null)
            .ToList();

        // Assert
        filters.Should().NotBeEmpty();
        filters.Should().NotContain(f => f!.Contains('[') || f.Contains(']'));
        filters.Should().NotContain(f => f!.Contains("= 0", StringComparison.Ordinal) || f.Contains("= 1", StringComparison.Ordinal));
    }

    [Fact]
    public void Model_MapsEveryCaseInsensitiveColumnToCitext()
    {
        // Arrange
        var model = BuildModel();

        // Act
        var notCitext = CaseInsensitiveColumns.All
            .Where(column =>
            {
                var property = model.FindEntityType(column.Entity)?.FindProperty(column.Property);

                return property is null || property.GetColumnType() != "citext";
            })
            .Select(column => $"{column.Entity.Name}.{column.Property}")
            .ToList();

        // Assert
        notCitext.Should().BeEmpty();
    }

    [Theory]
    [InlineData(typeof(Capital))]
    [InlineData(typeof(TransferRequest))]
    public void Model_MapsRowVersionAsGeneratedConcurrencyToken(Type entity)
    {
        // Arrange
        var model = BuildModel();

        // Act
        var property = model.FindEntityType(entity)!.FindProperty(nameof(Capital.RowVersion))!;

        // Assert
        property.IsConcurrencyToken.Should().BeTrue();
        property.GetColumnType().Should().Be("bytea");
        property.ValueGenerated.Should().Be(Microsoft.EntityFrameworkCore.Metadata.ValueGenerated.OnAddOrUpdate);
    }

    [Fact]
    public void Model_NormalizesEveryDateTimeOffsetToUtc()
    {
        // Arrange
        var model = BuildModel();

        // Act
        var withoutConverter = model.GetEntityTypes()
            .SelectMany(e => e.GetProperties())
            .Where(p => p.ClrType == typeof(DateTimeOffset) || p.ClrType == typeof(DateTimeOffset?))
            .Where(p => p.GetValueConverter() is not UtcDateTimeOffsetConverter)
            .Select(p => $"{p.DeclaringType.DisplayName()}.{p.Name}")
            .ToList();

        // Assert
        withoutConverter.Should().BeEmpty();
    }

    private static IModel BuildModel()
    {
        var builder = new DbContextOptionsBuilder<DeedDbContext>();
        builder.UseDeedDatabase(FakeConnection);

        using var context = new DeedDbContext(builder.Options);

        return context.GetService<IDesignTimeModel>().Model;
    }
}
