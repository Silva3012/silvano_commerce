using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SilvanoCommerce.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddStoreSettings : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "StoreSettings",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    StoreName = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    HeroEyebrow = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    HeroHeadline = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    HeroSubtext = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    SearchPlaceholder = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    BusinessDescription = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_StoreSettings", x => x.Id);
                });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "StoreSettings");
        }
    }
}
