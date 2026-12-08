using Deed.DataMigrator;

const int InvalidArguments = 64;
const int Failed = 3;
const int Cancelled = 130;

var options = MigratorOptionsParser.Parse(args);

if (options is null)
{
    Console.Error.WriteLine(MigratorOptionsParser.Usage);

    return InvalidArguments;
}

using var cancellation = new CancellationTokenSource();

Console.CancelKeyPress += (_, eventArgs) =>
{
    eventArgs.Cancel = true;
    cancellation.Cancel();
};

try
{
    return await MigrationRunner.RunAsync(options, cancellation.Token);
}
catch (OperationCanceledException)
{
    Console.Error.WriteLine("Cancelled. The target may hold partial data; re-run with --truncate-target.");

    return Cancelled;
}
catch (Exception exception)
{
    Console.Error.WriteLine($"The data migration failed: {exception.Message}");

    return Failed;
}
