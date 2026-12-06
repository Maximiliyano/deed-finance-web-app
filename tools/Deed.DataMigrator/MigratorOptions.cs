namespace Deed.DataMigrator;

internal sealed record MigratorOptions(
    string Source,
    string Target,
    bool DryRun,
    bool TruncateTarget,
    bool SkipMigrate,
    int BatchSize);
