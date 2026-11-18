using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SilvanoCommerce.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class InventoryConcurrency : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // xmin is Postgres's own system column: Npgsql leaves this out of the SQL, it only records the mapping.
            migrationBuilder.AddColumn<uint>(
                name: "xmin",
                table: "Inventories",
                type: "xid",
                rowVersion: true,
                nullable: false,
                defaultValue: 0u);

            // Rows that already oversold (possible before this change) would stop the constraint being added.
            migrationBuilder.Sql("UPDATE \"Inventories\" SET \"Quantity\" = 0 WHERE \"Quantity\" < 0;");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Inventories_Quantity_NotNegative",
                table: "Inventories",
                sql: "\"Quantity\" >= 0");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_Inventories_Quantity_NotNegative",
                table: "Inventories");

            migrationBuilder.DropColumn(
                name: "xmin",
                table: "Inventories");
        }
    }
}
