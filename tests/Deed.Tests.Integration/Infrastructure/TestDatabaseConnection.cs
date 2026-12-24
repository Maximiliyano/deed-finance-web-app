using Npgsql;

namespace Deed.Tests.Integration.Infrastructure;

internal static class TestDatabaseConnection
{
    public static string Describe(string connectionString)
    {
        var builder = new NpgsqlConnectionStringBuilder(connectionString);

        return $"Host={builder.Host}; Port={builder.Port}; Database={builder.Database}; Username={builder.Username}";
    }
}
