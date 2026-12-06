using System.Reflection;

namespace Deed.Infrastructure.Postgres;

internal static class SqlScripts
{
    public static string Read(string fileName)
    {
        var assembly = typeof(SqlScripts).Assembly;
        var resource = assembly
            .GetManifestResourceNames()
            .Single(name => name.EndsWith($".Sql.{fileName}", StringComparison.Ordinal));

        using var stream = assembly.GetManifestResourceStream(resource)
            ?? throw new InvalidOperationException($"SQL script {fileName} is not embedded.");
        using var reader = new StreamReader(stream);

        return reader.ReadToEnd();
    }
}
