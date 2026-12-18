using System.Data;
using Deed.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Deed.DataMigrator;

internal static class SequenceResetter
{
    private const string ProcedureName = "deed_reset_sequences";

    public static async Task ResetAsync(
        DeedDbContext target,
        CancellationToken cancellationToken)
    {
        await target.Database.OpenConnectionAsync(cancellationToken);

        try
        {
            await using var command = target.Database.GetDbConnection().CreateCommand();
            command.CommandText = ProcedureName;
            command.CommandType = CommandType.StoredProcedure;

            await command.ExecuteNonQueryAsync(cancellationToken);
        }
        finally
        {
            await target.Database.CloseConnectionAsync();
        }
    }
}
