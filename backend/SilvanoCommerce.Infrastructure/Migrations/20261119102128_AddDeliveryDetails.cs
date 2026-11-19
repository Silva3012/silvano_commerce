using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SilvanoCommerce.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddDeliveryDetails : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "CollectionDetails",
                table: "StoreSettings",
                type: "character varying(300)",
                maxLength: 300,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "DeliveryDetails",
                table: "StoreSettings",
                type: "character varying(300)",
                maxLength: 300,
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "OffersCollection",
                table: "StoreSettings",
                type: "boolean",
                nullable: false,
                // Existing stores offer both, as new ones do; the owner switches one off in store settings.
                defaultValue: true);

            migrationBuilder.AddColumn<bool>(
                name: "OffersDelivery",
                table: "StoreSettings",
                type: "boolean",
                nullable: false,
                // Existing stores offer both, as new ones do; the owner switches one off in store settings.
                defaultValue: true);

            migrationBuilder.AddColumn<string>(
                name: "DeliveryAddress_City",
                table: "Orders",
                type: "character varying(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "DeliveryAddress_Line1",
                table: "Orders",
                type: "character varying(200)",
                maxLength: 200,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "DeliveryAddress_Line2",
                table: "Orders",
                type: "character varying(200)",
                maxLength: 200,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "DeliveryAddress_PostalCode",
                table: "Orders",
                type: "character varying(4)",
                maxLength: 4,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "DeliveryAddress_Province",
                table: "Orders",
                type: "character varying(30)",
                maxLength: 30,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "DeliveryAddress_Suburb",
                table: "Orders",
                type: "character varying(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "FulfilmentMethod",
                table: "Orders",
                type: "character varying(20)",
                maxLength: 20,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "FulfilmentNote",
                table: "Orders",
                type: "character varying(500)",
                maxLength: 500,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "CollectionDetails",
                table: "StoreSettings");

            migrationBuilder.DropColumn(
                name: "DeliveryDetails",
                table: "StoreSettings");

            migrationBuilder.DropColumn(
                name: "OffersCollection",
                table: "StoreSettings");

            migrationBuilder.DropColumn(
                name: "OffersDelivery",
                table: "StoreSettings");

            migrationBuilder.DropColumn(
                name: "DeliveryAddress_City",
                table: "Orders");

            migrationBuilder.DropColumn(
                name: "DeliveryAddress_Line1",
                table: "Orders");

            migrationBuilder.DropColumn(
                name: "DeliveryAddress_Line2",
                table: "Orders");

            migrationBuilder.DropColumn(
                name: "DeliveryAddress_PostalCode",
                table: "Orders");

            migrationBuilder.DropColumn(
                name: "DeliveryAddress_Province",
                table: "Orders");

            migrationBuilder.DropColumn(
                name: "DeliveryAddress_Suburb",
                table: "Orders");

            migrationBuilder.DropColumn(
                name: "FulfilmentMethod",
                table: "Orders");

            migrationBuilder.DropColumn(
                name: "FulfilmentNote",
                table: "Orders");
        }
    }
}
