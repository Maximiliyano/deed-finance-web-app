using Deed.Infrastructure.Persistence.Constants;
using Microsoft.Extensions.Configuration;

namespace Deed.Infrastructure.Persistence;

public static class DeedDatabaseProviderReader
{
    public static DatabaseProvider Read(IConfiguration configuration)
    {
        var value = configuration.GetValue<string>(ConfigurationKeys.DatabaseProvider);

        return Enum.TryParse<DatabaseProvider>(value, ignoreCase: true, out var provider) && Enum.IsDefined(provider)
            ? provider
            : throw new InvalidOperationException(
                $"{ConfigurationKeys.DatabaseProvider} must be one of: {string.Join(", ", Enum.GetNames<DatabaseProvider>())}.");
    }
}
