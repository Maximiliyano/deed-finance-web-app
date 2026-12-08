using Deed.Infrastructure.Persistence;
using Deed.Infrastructure.Persistence.Constants;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;

namespace Deed.Tests.Unit.Infrastructure.Postgres;

public sealed class PostgresMigrationsTests
{
    private const string FakeConnection = "Host=localhost; Database=model_only; Username=postgres; Password=none";

    [Fact]
    public void PostgresMigrations_MatchTheCurrentModel()
    {
        // Arrange
        var builder = new DbContextOptionsBuilder<DeedDbContext>();
        builder.UseDeedDatabase(DatabaseProvider.PostgreSql, FakeConnection);

        using var context = new DeedDbContext(builder.Options);

        // Act
        var hasPendingChanges = context.Database.HasPendingModelChanges();

        // Assert
        hasPendingChanges.Should().BeFalse("every model change needs a migration in Deed.Infrastructure.Postgres");
    }
}
