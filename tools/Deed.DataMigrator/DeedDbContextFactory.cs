using Deed.Infrastructure.Persistence;
using Deed.Infrastructure.Persistence.Constants;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace Deed.DataMigrator;

internal static class DeedDbContextFactory
{
    public static DeedDbContext Create(
        DatabaseProvider provider,
        string connectionString)
    {
        var builder = new DbContextOptionsBuilder<DeedDbContext>();

        builder.UseDeedDatabase(provider, connectionString)
            .ConfigureWarnings(w => w.Ignore(RelationalEventId.PendingModelChangesWarning));

        return new DeedDbContext(builder.Options);
    }
}
