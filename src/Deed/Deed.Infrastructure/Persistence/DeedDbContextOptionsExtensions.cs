using Deed.Infrastructure.Persistence.Constants;
using Microsoft.EntityFrameworkCore;

namespace Deed.Infrastructure.Persistence;

public static class DeedDbContextOptionsExtensions
{
    public const string PostgresMigrationsAssembly = "Deed.Infrastructure.Postgres";

    public static DbContextOptionsBuilder UseDeedDatabase(
        this DbContextOptionsBuilder options,
        DatabaseProvider provider,
        string? connectionString)
    {
        return provider switch
        {
            DatabaseProvider.SqlServer => options.UseSqlServer(
                connectionString,
                sql => sql
                    .EnableRetryOnFailure(maxRetryCount: 3, maxRetryDelay: TimeSpan.FromSeconds(5), errorNumbersToAdd: null)
                    .CommandTimeout(30)),
            DatabaseProvider.PostgreSql => options.UseNpgsql(
                connectionString,
                npgsql => npgsql
                    .EnableRetryOnFailure(maxRetryCount: 3, maxRetryDelay: TimeSpan.FromSeconds(5), errorCodesToAdd: null)
                    .CommandTimeout(30)
                    .MigrationsAssembly(PostgresMigrationsAssembly)),
            _ => throw new ArgumentOutOfRangeException(nameof(provider), provider, "Unknown database provider.")
        };
    }
}
