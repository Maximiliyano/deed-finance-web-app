using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Deed.Infrastructure.Postgres.Migrations
{
    /// <inheritdoc />
    public partial class AddPostgresDatabaseObjects : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(SqlScripts.Read("row_version.sql"));
            migrationBuilder.Sql(SqlScripts.Read("reset_sequences.sql"));
            migrationBuilder.Sql("CALL deed_reset_sequences();");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(SqlScripts.Read("reset_sequences_down.sql"));
            migrationBuilder.Sql(SqlScripts.Read("row_version_down.sql"));
        }
    }
}
