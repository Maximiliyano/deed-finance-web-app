using Deed.DataMigrator;
using Deed.Infrastructure.Persistence;
using Deed.Infrastructure.Persistence.Constants;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata;

namespace Deed.Tests.Unit.DataMigrator;

public sealed class CopyPlanTests
{
    private const string FakeSqlServerConnection = "Server=localhost; Database=model_only; User Id=sa; Password=none; TrustServerCertificate=True";

    [Fact]
    public void CopyPlan_CoversEveryEntityOfTheModel()
    {
        // Arrange
        var entities = BuildContextModel().GetEntityTypes().Select(e => e.ClrType.Name).ToList();

        // Act
        var missing = entities.Except(CopyPlan.Tables.Select(t => t.Name)).ToList();

        // Assert
        missing.Should().BeEmpty();
    }

    [Fact]
    public void CopyPlan_ListsEveryTableOnce()
    {
        // Arrange

        // Act
        var duplicates = CopyPlan.Tables.GroupBy(t => t.Name).Where(g => g.Count() > 1).Select(g => g.Key).ToList();

        // Assert
        duplicates.Should().BeEmpty();
    }

    [Fact]
    public void CopyPlan_CopiesPrincipalsBeforeTheirDependents()
    {
        // Arrange
        var model = BuildContextModel();
        var order = CopyPlan.Tables.Select((table, index) => (table.Name, index)).ToDictionary(x => x.Name, x => x.index);

        // Act
        var violations = model.GetEntityTypes()
            .SelectMany(entity => entity.GetForeignKeys()
                .Where(key => key.PrincipalEntityType != entity)
                .Select(key => (Dependent: entity.ClrType.Name, Principal: key.PrincipalEntityType.ClrType.Name)))
            .Where(pair => order[pair.Principal] > order[pair.Dependent])
            .Select(pair => $"{pair.Dependent} -> {pair.Principal}")
            .ToList();

        // Assert
        violations.Should().BeEmpty();
    }

    private static IModel BuildContextModel()
    {
        var builder = new DbContextOptionsBuilder<DeedDbContext>();
        builder.UseDeedDatabase(DatabaseProvider.SqlServer, FakeSqlServerConnection);

        using var context = new DeedDbContext(builder.Options);

        return context.GetService<IDesignTimeModel>().Model;
    }
}
