using System.Globalization;
using Npgsql;

namespace Deed.Tests.Integration.Infrastructure;

internal static class TestDatabaseConnection
{
    private const int DefaultPort = 8003;

    public static string Describe(string connectionString)
    {
        var builder = new NpgsqlConnectionStringBuilder(connectionString);

        return $"Host={builder.Host}; Port={builder.Port}; Database={builder.Database}; Username={builder.Username}";
    }

    public static string? FromDotEnv()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "docker-compose.yml")))
        {
            directory = directory.Parent;
        }

        if (directory is null)
        {
            return null;
        }

        var path = Path.Combine(directory.FullName, ".env");
        if (!File.Exists(path))
        {
            return null;
        }

        var values = ReadValues(path);
        if (!values.TryGetValue("POSTGRES_PASSWORD", out var password) || password.Length == 0)
        {
            return null;
        }

        var port = values.TryGetValue("POSTGRES_PORT", out var portText) &&
                   int.TryParse(portText, NumberStyles.None, CultureInfo.InvariantCulture, out var parsed)
            ? parsed
            : DefaultPort;

        return new NpgsqlConnectionStringBuilder
        {
            Host = "localhost",
            Port = port,
            Database = values.GetValueOrDefault("POSTGRES_DB", "deed"),
            Username = values.GetValueOrDefault("POSTGRES_USER", "deed"),
            Password = password
        }.ConnectionString;
    }

    private static Dictionary<string, string> ReadValues(string path)
    {
        var values = new Dictionary<string, string>(StringComparer.Ordinal);

        foreach (var rawLine in File.ReadAllLines(path))
        {
            var line = rawLine.Trim();
            var separator = line.IndexOf('=');
            if (line.Length == 0 || line[0] == '#' || separator <= 0)
            {
                continue;
            }

            values[line[..separator].Trim()] = line[(separator + 1)..].Trim().Trim('"', '\'');
        }

        return values;
    }
}
