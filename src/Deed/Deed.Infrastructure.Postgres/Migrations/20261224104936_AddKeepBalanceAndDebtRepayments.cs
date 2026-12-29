using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Deed.Infrastructure.Postgres.Migrations
{
    /// <inheritdoc />
    public partial class AddKeepBalanceAndDebtRepayments : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "KeepBalanceOnConvert",
                table: "UserSettings",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<decimal>(
                name: "RepaidAmount",
                table: "Debts",
                type: "numeric(18,2)",
                precision: 18,
                scale: 2,
                nullable: false,
                defaultValue: 0m);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "KeepBalanceOnConvert",
                table: "UserSettings");

            migrationBuilder.DropColumn(
                name: "RepaidAmount",
                table: "Debts");
        }
    }
}
