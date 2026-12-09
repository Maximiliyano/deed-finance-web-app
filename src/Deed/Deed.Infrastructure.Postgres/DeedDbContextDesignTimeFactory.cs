using Deed.Infrastructure.Persistence;
using Deed.Infrastructure.Persistence.Constants;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace Deed.Infrastructure.Postgres;

public sealed class DeedDbContextDesignTimeFactory : IDesignTimeDbContextFactory<DeedDbContext>
{
    private const string ConnectionVariable = "DEED_DESIGN_CONNECTION";

    public DeedDbContext CreateDbContext(string[] args)
    {
        var connection = Environment.GetEnvironmentVariable(ConnectionVariable);

        if (string.IsNullOrWhiteSpace(connection))
        {
            throw new InvalidOperationException($"Set the {ConnectionVariable} environment variable to a PostgreSQL connection string.");
        }

        var builder = new DbContextOptionsBuilder<DeedDbContext>();
        builder.UseDeedDatabase(DatabaseProvider.PostgreSql, connection);

        return new DeedDbContext(builder.Options);
    }
}
