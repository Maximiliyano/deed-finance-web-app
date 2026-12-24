using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Deed.Infrastructure.Postgres.Migrations
{
    /// <inheritdoc />
    public partial class AddDefaultCategories : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(SqlScripts.Read("add_default_categories.sql"));
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(SqlScripts.Read("add_default_categories_down.sql"));
        }
    }
}
