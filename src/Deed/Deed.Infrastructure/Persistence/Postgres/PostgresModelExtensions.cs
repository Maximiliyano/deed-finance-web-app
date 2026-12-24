using Microsoft.EntityFrameworkCore;

namespace Deed.Infrastructure.Persistence.Postgres;

internal static class PostgresModelExtensions
{
    public static ModelBuilder ApplyPostgresConventions(this ModelBuilder builder)
    {
        builder.HasPostgresExtension("citext");

        foreach (var (entity, property) in CaseInsensitiveColumns.All)
        {
            builder.Entity(entity).Property(property).HasColumnType("citext");
        }

        return builder;
    }
}
