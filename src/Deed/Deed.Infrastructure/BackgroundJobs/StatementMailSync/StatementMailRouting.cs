using Deed.Application.BankConnections.Statements;

namespace Deed.Infrastructure.BackgroundJobs.StatementMailSync;

internal static class StatementMailRouting
{
    internal static bool IsAddressedTo(IEnumerable<string?> recipients, string baseAddress, IReadOnlySet<string>? keys)
    {
        if (keys is null)
        {
            return true;
        }

        if (keys.Count == 0)
        {
            return false;
        }

        return StatementMailAddress
            .ExtractKeys(recipients, baseAddress)
            .Any(found => keys.Any(key => string.Equals(key, found, StringComparison.OrdinalIgnoreCase)));
    }
}
