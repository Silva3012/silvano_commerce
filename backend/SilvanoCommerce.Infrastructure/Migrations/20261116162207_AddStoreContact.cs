using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SilvanoCommerce.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddStoreContact : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "Address",
                table: "StoreSettings",
                type: "character varying(300)",
                maxLength: 300,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ContactEmail",
                table: "StoreSettings",
                type: "character varying(320)",
                maxLength: 320,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ContactPhone",
                table: "StoreSettings",
                type: "character varying(30)",
                maxLength: 30,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "FacebookUrl",
                table: "StoreSettings",
                type: "character varying(300)",
                maxLength: 300,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "InstagramUrl",
                table: "StoreSettings",
                type: "character varying(300)",
                maxLength: 300,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "TikTokUrl",
                table: "StoreSettings",
                type: "character varying(300)",
                maxLength: 300,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "WhatsAppNumber",
                table: "StoreSettings",
                type: "character varying(30)",
                maxLength: 30,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "YouTubeUrl",
                table: "StoreSettings",
                type: "character varying(300)",
                maxLength: 300,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "Address",
                table: "StoreSettings");

            migrationBuilder.DropColumn(
                name: "ContactEmail",
                table: "StoreSettings");

            migrationBuilder.DropColumn(
                name: "ContactPhone",
                table: "StoreSettings");

            migrationBuilder.DropColumn(
                name: "FacebookUrl",
                table: "StoreSettings");

            migrationBuilder.DropColumn(
                name: "InstagramUrl",
                table: "StoreSettings");

            migrationBuilder.DropColumn(
                name: "TikTokUrl",
                table: "StoreSettings");

            migrationBuilder.DropColumn(
                name: "WhatsAppNumber",
                table: "StoreSettings");

            migrationBuilder.DropColumn(
                name: "YouTubeUrl",
                table: "StoreSettings");
        }
    }
}
