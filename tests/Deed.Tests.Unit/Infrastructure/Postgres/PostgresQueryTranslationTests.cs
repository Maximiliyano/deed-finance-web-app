using Deed.Application.BudgetEstimations.Specifications;
using Deed.Application.Tags.Specifications;
using Deed.Infrastructure.Persistence;
using Deed.Infrastructure.Persistence.Abstractions;
using Deed.Infrastructure.Persistence.Constants;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;

namespace Deed.Tests.Unit.Infrastructure.Postgres;

public sealed class PostgresQueryTranslationTests
{
    private const string FakeConnection = "Host=localhost; Database=model_only; Username=postgres; Password=none";

    [Fact]
    public void TagByNameSpecification_TranslatesToEqualityOnTheName()
    {
        // Arrange
        using var context = CreateContext();
        var specification = new TagByNameSpecification("Food");

        // Act
        var sql = SpecificationEvaluator.GetQuery(context.Tags, specification).ToQueryString();

        // Assert
        sql.Should().Contain("\"Name\" = @name");
    }

    [Fact]
    public void SpecificationEvaluator_OrderedSpecification_AddsIdAsTieBreaker()
    {
        // Arrange
        using var context = CreateContext();
        var specification = new BudgetEstimationsByUserSpecification(DateTime.UnixEpoch, DateTime.UnixEpoch.AddYears(1), "owner");

        // Act
        var sql = SpecificationEvaluator.GetQuery(context.BudgetEstimations, specification).ToQueryString();

        // Assert
        sql.Should().MatchRegex("ORDER BY .*\"OrderIndex\", .*\"Id\"");
    }

    private static DeedDbContext CreateContext()
    {
        var builder = new DbContextOptionsBuilder<DeedDbContext>();
        builder.UseDeedDatabase(DatabaseProvider.PostgreSql, FakeConnection);

        return new DeedDbContext(builder.Options);
    }
}
