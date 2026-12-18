using Deed.Infrastructure.Persistence;

namespace Deed.DataMigrator;

internal static class MigrationVerifier
{
    public static async Task<bool> VerifyAsync(
        DeedDbContext source,
        DeedDbContext target,
        CancellationToken cancellationToken)
    {
        var allMatch = true;

        Console.WriteLine();
        Console.WriteLine($"{"Table",-26}{"Source",10}{"Target",10}{"Max id src",12}{"Max id dst",12}  Result");

        foreach (var table in CopyPlan.Tables)
        {
            var sourceCount = await table.CountAsync(source, cancellationToken);
            var targetCount = await table.CountAsync(target, cancellationToken);
            var sourceMax = await table.MaxIdAsync(source, cancellationToken);
            var targetMax = await table.MaxIdAsync(target, cancellationToken);
            var match = sourceCount == targetCount && sourceMax == targetMax;

            allMatch &= match;

            Console.WriteLine($"{table.Name,-26}{sourceCount,10}{targetCount,10}{sourceMax,12}{targetMax,12}  {(match ? "OK" : "MISMATCH")}");
        }

        Console.WriteLine();
        Console.WriteLine($"{"Sum",-32}{"Source",22}{"Target",22}  Result");

        foreach (var sum in CopyPlan.Sums)
        {
            var sourceSum = await sum.SumAsync(source, cancellationToken);
            var targetSum = await sum.SumAsync(target, cancellationToken);
            var match = sourceSum == targetSum;

            allMatch &= match;

            Console.WriteLine($"{sum.Name,-32}{sourceSum,22:0.0000}{targetSum,22:0.0000}  {(match ? "OK" : "MISMATCH")}");
        }

        return allMatch;
    }
}
