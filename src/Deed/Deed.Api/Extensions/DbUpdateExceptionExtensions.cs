using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Deed.Api.Extensions;

internal static class DbUpdateExceptionExtensions
{
    public static bool IsUniqueViolation(this DbUpdateException exception)
        => exception.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation };
}
