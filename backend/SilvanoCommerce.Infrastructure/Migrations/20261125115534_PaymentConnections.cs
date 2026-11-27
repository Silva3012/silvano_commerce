using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SilvanoCommerce.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class PaymentConnections : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "PaymentCheckoutId",
                table: "Orders",
                type: "character varying(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.CreateTable(
                name: "StorePaymentConnections",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    StoreId = table.Column<Guid>(type: "uuid", nullable: false),
                    Provider = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    Settings = table.Column<string>(type: "jsonb", nullable: false),
                    Secrets = table.Column<string>(type: "jsonb", nullable: false),
                    WebhookId = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_StorePaymentConnections", x => x.Id);
                    table.ForeignKey(
                        name: "FK_StorePaymentConnections_Stores_StoreId",
                        column: x => x.StoreId,
                        principalTable: "Stores",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Orders_PaymentCheckoutId",
                table: "Orders",
                column: "PaymentCheckoutId");

            migrationBuilder.CreateIndex(
                name: "IX_StorePaymentConnections_StoreId_Provider",
                table: "StorePaymentConnections",
                columns: new[] { "StoreId", "Provider" },
                unique: true);

            // Existing PayFast connections move across unchanged: the merchant id becomes a setting, and the key and
            // passphrase keep their already-encrypted values (no decryption needed), so connected stores keep working.
            migrationBuilder.Sql("""
                INSERT INTO "StorePaymentConnections" ("Id", "StoreId", "Provider", "Settings", "Secrets", "WebhookId", "CreatedAt", "UpdatedAt")
                SELECT "Id", "StoreId", "Provider",
                       jsonb_build_object('merchantId', "MerchantId"),
                       jsonb_strip_nulls(jsonb_build_object('merchantKey', "ProtectedMerchantKey", 'passphrase', "ProtectedPassphrase")),
                       NULL, "UpdatedAt", "UpdatedAt"
                FROM "StorePaymentSettings";
                """);

            migrationBuilder.DropTable(
                name: "StorePaymentSettings");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Orders_PaymentCheckoutId",
                table: "Orders");

            migrationBuilder.DropColumn(
                name: "PaymentCheckoutId",
                table: "Orders");

            migrationBuilder.CreateTable(
                name: "StorePaymentSettings",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    MerchantId = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    ProtectedMerchantKey = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: false),
                    ProtectedPassphrase = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    Provider = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    StoreId = table.Column<Guid>(type: "uuid", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_StorePaymentSettings", x => x.Id);
                    table.ForeignKey(
                        name: "FK_StorePaymentSettings_Stores_StoreId",
                        column: x => x.StoreId,
                        principalTable: "Stores",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_StorePaymentSettings_StoreId",
                table: "StorePaymentSettings",
                column: "StoreId",
                unique: true);

            // Back to one gateway per store: only PayFast rows fit the old table (Yoco connections are lost).
            migrationBuilder.Sql("""
                INSERT INTO "StorePaymentSettings" ("Id", "StoreId", "Provider", "MerchantId", "ProtectedMerchantKey", "ProtectedPassphrase", "UpdatedAt")
                SELECT "Id", "StoreId", "Provider", "Settings"->>'merchantId', "Secrets"->>'merchantKey', "Secrets"->>'passphrase', "UpdatedAt"
                FROM "StorePaymentConnections"
                WHERE "Provider" = 'PayFast';
                """);

            migrationBuilder.DropTable(
                name: "StorePaymentConnections");
        }
    }
}
