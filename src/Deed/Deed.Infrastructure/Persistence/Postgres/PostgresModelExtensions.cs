using Deed.Domain.Entities;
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

        foreach (var entityType in builder.Model.GetEntityTypes())
        {
            foreach (var index in entityType.GetIndexes())
            {
                var filter = index.GetFilter();

                if (filter is not null)
                {
                    index.SetFilter(PostgresIndexFilter.Rewrite(filter));
                }
            }
        }

        NpgsqlIndexBuilderExtensions.IncludeProperties(
            builder.Entity<BankNotification>()
                .HasIndex(n => new { n.CreatedBy, n.Kind, n.OccurredAt, n.Id }),
            n => new { n.BankConnectionId, n.ImportStatus, n.Type, n.Direction, n.Currency, n.Amount });

        builder.Entity<Capital>()
            .Property(c => c.RowVersion)
            .HasColumnType("bytea")
            .IsConcurrencyToken()
            .ValueGeneratedOnAddOrUpdate();

        builder.Entity<TransferRequest>()
            .Property(r => r.RowVersion)
            .HasColumnType("bytea")
            .IsConcurrencyToken()
            .ValueGeneratedOnAddOrUpdate();

        return builder;
    }
}
