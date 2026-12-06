using Deed.DataMigrator;

var options = MigratorOptionsParser.Parse(args);

if (options is null)
{
    Console.Error.WriteLine(MigratorOptionsParser.Usage);

    return 64;
}

using var cancellation = new CancellationTokenSource();

Console.CancelKeyPress += (_, eventArgs) =>
{
    eventArgs.Cancel = true;
    cancellation.Cancel();
};

return await MigrationRunner.RunAsync(options, cancellation.Token);
