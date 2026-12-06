using Deed.Infrastructure.Persistence;
using Deed.Infrastructure.Persistence.Constants;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace Deed.Infrastructure.Postgres;

public sealed class DeedDbContextDesignTimeFactory : IDesignTimeDbContextFactory<DeedDbContext>
{
    private const string ConnectionVariable = "DEED_DESIGN_CONNECTION";

    private const string LocalConnection = "Host=localhost; Port=8003; Database=DeedDB; Username=postgres; Password=Passw0rd.";

    public DeedDbContext CreateDbContext(string[] args)
    {
        var connection = Environment.GetEnvironmentVariable(ConnectionVariable) ?? LocalConnection;

        var builder = new DbContextOptionsBuilder<DeedDbContext>();
        builder.UseDeedDatabase(DatabaseProvider.PostgreSql, connection);

        return new DeedDbContext(builder.Options);
    }
}
