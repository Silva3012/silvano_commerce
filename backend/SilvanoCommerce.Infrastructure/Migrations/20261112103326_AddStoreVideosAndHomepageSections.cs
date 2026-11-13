using System;
using System.Collections.Generic;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SilvanoCommerce.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddStoreVideosAndHomepageSections : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<List<string>>(
                name: "HomepageSections",
                table: "StoreSettings",
                type: "text[]",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "SpotlightProductId",
                table: "StoreSettings",
                type: "uuid",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "StoreVideos",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    StoreId = table.Column<Guid>(type: "uuid", nullable: false),
                    Title = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    YouTubeVideoId = table.Column<string>(type: "character varying(11)", maxLength: 11, nullable: false),
                    DisplayOrder = table.Column<int>(type: "integer", nullable: false),
                    IsActive = table.Column<bool>(type: "boolean", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_StoreVideos", x => x.Id);
                    table.ForeignKey(
                        name: "FK_StoreVideos_Stores_StoreId",
                        column: x => x.StoreId,
                        principalTable: "Stores",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_StoreVideos_StoreId_DisplayOrder",
                table: "StoreVideos",
                columns: new[] { "StoreId", "DisplayOrder" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "StoreVideos");

            migrationBuilder.DropColumn(
                name: "HomepageSections",
                table: "StoreSettings");

            migrationBuilder.DropColumn(
                name: "SpotlightProductId",
                table: "StoreSettings");
        }
    }
}
