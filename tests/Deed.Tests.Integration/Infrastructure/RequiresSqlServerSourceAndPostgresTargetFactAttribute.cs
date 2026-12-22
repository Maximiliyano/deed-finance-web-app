namespace Deed.Tests.Integration.Infrastructure;

[AttributeUsage(AttributeTargets.Method)]
public sealed class RequiresSqlServerSourceAndPostgresTargetFactAttribute : FactAttribute
{
    public const string TargetVariable = "DEED_MIGRATOR_TARGET_CONNECTION";

    public RequiresSqlServerSourceAndPostgresTargetFactAttribute()
    {
        var provider = Environment.GetEnvironmentVariable("DEED_TEST_PROVIDER");
        var runsOnPostgres = string.Equals(provider, "PostgreSql", StringComparison.OrdinalIgnoreCase);

        if (runsOnPostgres || string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable(TargetVariable)))
        {
            Skip = $"Needs DEED_TEST_PROVIDER=SqlServer and {TargetVariable} pointing at a PostgreSQL server.";
        }
    }
}
