using Deed.Domain.Entities;
using Deed.Infrastructure.Persistence;
using Deed.Infrastructure.Persistence.Constants;
using Deed.Infrastructure.Persistence.Postgres;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata;

namespace Deed.Tests.Unit.Infrastructure.Postgres;

public sealed class PostgresModelTests
{
    private const string FakeConnection = "Host=localhost; Database=model_only; Username=postgres; Password=none";

    private const string FakeSqlServerConnection = "Server=localhost; Database=model_only; User Id=sa; Password=none; TrustServerCertificate=True";

    [Fact]
    public void PostgresModel_HasNoSqlServerBracketsInIndexFilters()
    {
        // Arrange
        var model = BuildModel(DatabaseProvider.PostgreSql);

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
    public void SqlServerModel_KeepsItsOriginalIndexFilters()
    {
        // Arrange
        var model = BuildModel(DatabaseProvider.SqlServer);

        // Act
        var filters = model.GetEntityTypes()
            .SelectMany(e => e.GetIndexes())
            .Select(i => i.GetFilter())
            .Where(f => f is not null)
            .ToList();

        // Assert
        filters.Should().Contain("[IsDeleted] = 0");
        filters.Should().NotContain(f => f!.Contains('"'));
    }

    [Fact]
    public void PostgresModel_MapsEveryCaseInsensitiveColumnToCitext()
    {
        // Arrange
        var model = BuildModel(DatabaseProvider.PostgreSql);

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

    [Fact]
    public void SqlServerModel_DoesNotUseCitext()
    {
        // Arrange
        var model = BuildModel(DatabaseProvider.SqlServer);

        // Act
        var property = model.FindEntityType(typeof(Tag))!.FindProperty(nameof(Tag.Name))!;

        // Assert
        property.GetColumnType().Should().NotBe("citext");
    }

    [Theory]
    [InlineData(typeof(Capital))]
    [InlineData(typeof(TransferRequest))]
    public void PostgresModel_MapsRowVersionAsGeneratedConcurrencyToken(Type entity)
    {
        // Arrange
        var model = BuildModel(DatabaseProvider.PostgreSql);

        // Act
        var property = model.FindEntityType(entity)!.FindProperty(nameof(Capital.RowVersion))!;

        // Assert
        property.IsConcurrencyToken.Should().BeTrue();
        property.GetColumnType().Should().Be("bytea");
        property.ValueGenerated.Should().Be(Microsoft.EntityFrameworkCore.Metadata.ValueGenerated.OnAddOrUpdate);
    }

    [Fact]
    public void PostgresModel_NormalizesEveryDateTimeOffsetToUtc()
    {
        // Arrange
        var model = BuildModel(DatabaseProvider.PostgreSql);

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

    [Fact]
    public void SqlServerModel_DoesNotConvertDateTimeOffsets()
    {
        // Arrange
        var model = BuildModel(DatabaseProvider.SqlServer);

        // Act
        var converted = model.GetEntityTypes()
            .SelectMany(e => e.GetProperties())
            .Where(p => p.ClrType == typeof(DateTimeOffset) || p.ClrType == typeof(DateTimeOffset?))
            .Where(p => p.GetValueConverter() is UtcDateTimeOffsetConverter)
            .ToList();

        // Assert
        converted.Should().BeEmpty();
    }

    private static IModel BuildModel(DatabaseProvider provider)
    {
        var builder = new DbContextOptionsBuilder<DeedDbContext>();
        builder.UseDeedDatabase(
            provider,
            provider == DatabaseProvider.PostgreSql ? FakeConnection : FakeSqlServerConnection);

        using var context = new DeedDbContext(builder.Options);

        return context.GetService<IDesignTimeModel>().Model;
    }
}
