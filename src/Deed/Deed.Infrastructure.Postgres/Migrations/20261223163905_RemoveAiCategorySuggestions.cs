using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Deed.Infrastructure.Postgres.Migrations
{
    /// <inheritdoc />
    public partial class RemoveAiCategorySuggestions : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "AiCategorySuggestionsEnabled",
                table: "UserSettings");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "AiCategorySuggestionsEnabled",
                table: "UserSettings",
                type: "boolean",
                nullable: false,
                defaultValue: false);
        }
    }
}
