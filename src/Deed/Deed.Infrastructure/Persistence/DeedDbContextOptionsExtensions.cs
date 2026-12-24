using Microsoft.EntityFrameworkCore;

namespace Deed.Infrastructure.Persistence;

public static class DeedDbContextOptionsExtensions
{
    public const string PostgresMigrationsAssembly = "Deed.Infrastructure.Postgres";

    public static DbContextOptionsBuilder UseDeedDatabase(
        this DbContextOptionsBuilder options,
        string? connectionString)
        => options.UseNpgsql(
            connectionString,
            npgsql => npgsql
                .EnableRetryOnFailure(maxRetryCount: 3, maxRetryDelay: TimeSpan.FromSeconds(5), errorCodesToAdd: null)
                .CommandTimeout(30)
                .MigrationsAssembly(PostgresMigrationsAssembly));
}
