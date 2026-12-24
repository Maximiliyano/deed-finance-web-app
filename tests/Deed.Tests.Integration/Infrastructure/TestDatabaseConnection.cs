using Npgsql;

namespace Deed.Tests.Integration.Infrastructure;

internal static class TestDatabaseConnection
{
    public const string OverrideVariable = "DEED_TEST_CONNECTION";

    private const string EnvFileName = ".env";

    public static string Resolve(string? configuredConnection)
    {
        var overridden = Environment.GetEnvironmentVariable(OverrideVariable);

        if (!string.IsNullOrWhiteSpace(overridden))
        {
            return overridden;
        }

        var fromEnvFile = FromEnvFile(configuredConnection);

        return fromEnvFile ?? configuredConnection ?? string.Empty;
    }

    public static string Describe(string connectionString)
    {
        var builder = new NpgsqlConnectionStringBuilder(connectionString);

        return $"Host={builder.Host}; Port={builder.Port}; Database={builder.Database}; Username={builder.Username}";
    }

    private static string? FromEnvFile(string? configuredConnection)
    {
        var path = FindEnvFile();

        if (path is null)
        {
            return null;
        }

        var values = File.ReadAllLines(path)
            .Select(line => line.Trim())
            .Where(line => line.Length > 0 && line[0] != '#' && line.Contains('='))
            .Select(line => line.Split('=', 2))
            .GroupBy(parts => parts[0].Trim(), StringComparer.Ordinal)
            .ToDictionary(group => group.Key, group => group.Last()[1].Trim().Trim('"'), StringComparer.Ordinal);

        if (!values.TryGetValue("POSTGRES_PASSWORD", out var password) || password.Length == 0)
        {
            return null;
        }

        var builder = new NpgsqlConnectionStringBuilder(configuredConnection ?? string.Empty)
        {
            Host = "localhost",
            Port = values.TryGetValue("POSTGRES_PORT", out var port) && int.TryParse(port, out var parsed) ? parsed : 8003,
            Username = values.GetValueOrDefault("POSTGRES_USER") is { Length: > 0 } user ? user : "deed",
            Password = password
        };

        if (values.GetValueOrDefault("POSTGRES_DB") is { Length: > 0 } database)
        {
            builder.Database = database;
        }

        return builder.ConnectionString;
    }

    private static string? FindEnvFile()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);

        while (directory is not null)
        {
            var candidate = Path.Combine(directory.FullName, EnvFileName);

            if (File.Exists(candidate))
            {
                return candidate;
            }

            directory = directory.Parent;
        }

        return null;
    }
}
