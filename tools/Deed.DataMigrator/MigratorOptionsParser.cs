using System.Globalization;

namespace Deed.DataMigrator;

internal static class MigratorOptionsParser
{
    public const string SourceVariable = "DEED_SOURCE_CONNECTION";

    public const string TargetVariable = "DEED_TARGET_CONNECTION";

    private const int DefaultBatchSize = 1000;

    private static readonly HashSet<string> ValueOptions = new(StringComparer.OrdinalIgnoreCase)
    {
        "source",
        "target",
        "batch-size"
    };

    public static string Usage =>
        $"""
        Usage: Deed.DataMigrator --source <SQL Server connection> --target <PostgreSQL connection> [options]

          --dry-run           print source row counts and the state of the target, change nothing
          --truncate-target   delete every row in the target before copying
          --skip-migrate      do not apply the PostgreSQL migrations to the target first
          --batch-size <n>    rows per SaveChanges (default {DefaultBatchSize})

        The connection strings can also come from {SourceVariable} and {TargetVariable}.
        """;

    public static MigratorOptions? Parse(string[] args)
    {
        var values = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        var flags = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        var pending = new Queue<string>(args);

        while (pending.Count > 0)
        {
            var arg = pending.Dequeue();

            if (!arg.StartsWith("--", StringComparison.Ordinal))
            {
                return null;
            }

            var name = arg[2..];
            var separator = name.IndexOf('=', StringComparison.Ordinal);

            if (separator >= 0)
            {
                values[name[..separator]] = name[(separator + 1)..];
            }
            else if (ValueOptions.Contains(name) && pending.Count > 0)
            {
                values[name] = pending.Dequeue();
            }
            else
            {
                flags.Add(name);
            }
        }

        var source = values.GetValueOrDefault("source") ?? Environment.GetEnvironmentVariable(SourceVariable);
        var target = values.GetValueOrDefault("target") ?? Environment.GetEnvironmentVariable(TargetVariable);

        if (string.IsNullOrWhiteSpace(source) || string.IsNullOrWhiteSpace(target))
        {
            return null;
        }

        var batchSize = values.TryGetValue("batch-size", out var raw)
            && int.TryParse(raw, NumberStyles.None, CultureInfo.InvariantCulture, out var parsed)
            && parsed > 0
                ? parsed
                : DefaultBatchSize;

        return new MigratorOptions(
            source,
            target,
            flags.Contains("dry-run"),
            flags.Contains("truncate-target"),
            flags.Contains("skip-migrate"),
            batchSize);
    }
}
