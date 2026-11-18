using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SilvanoCommerce.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddDropsLabel : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "DropsLabel",
                table: "StoreSettings",
                type: "character varying(40)",
                maxLength: 40,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "DropsLabel",
                table: "StoreSettings");
        }
    }
}
