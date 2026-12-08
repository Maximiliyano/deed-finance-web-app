using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Deed.Api.Extensions;

internal static class DbUpdateExceptionExtensions
{
    private const int SqlServerUniqueIndexViolation = 2601;
    private const int SqlServerUniqueConstraintViolation = 2627;

    public static bool IsUniqueViolation(this DbUpdateException exception)
        => exception.InnerException switch
        {
            PostgresException { SqlState: PostgresErrorCodes.UniqueViolation } => true,
            SqlException { Number: SqlServerUniqueIndexViolation or SqlServerUniqueConstraintViolation } => true,
            _ => false
        };
}
