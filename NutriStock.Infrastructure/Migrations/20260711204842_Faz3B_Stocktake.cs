using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace NutriStock.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class Faz3B_Stocktake : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "StocktakeSessions",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    SessionNo = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    Status = table.Column<int>(type: "integer", nullable: false),
                    WarehouseId = table.Column<Guid>(type: "uuid", nullable: true),
                    Notes = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    CreatedByUserId = table.Column<Guid>(type: "uuid", nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    CompletedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_StocktakeSessions", x => x.Id);
                    table.ForeignKey(
                        name: "FK_StocktakeSessions_Warehouses_WarehouseId",
                        column: x => x.WarehouseId,
                        principalTable: "Warehouses",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                });

            migrationBuilder.CreateTable(
                name: "StocktakeCounts",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    StocktakeSessionId = table.Column<Guid>(type: "uuid", nullable: false),
                    ProductId = table.Column<Guid>(type: "uuid", nullable: false),
                    SystemQuantityAtCount = table.Column<decimal>(type: "numeric", nullable: false),
                    CountedQuantity = table.Column<decimal>(type: "numeric", nullable: false),
                    CountedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_StocktakeCounts", x => x.Id);
                    table.ForeignKey(
                        name: "FK_StocktakeCounts_Products_ProductId",
                        column: x => x.ProductId,
                        principalTable: "Products",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_StocktakeCounts_StocktakeSessions_StocktakeSessionId",
                        column: x => x.StocktakeSessionId,
                        principalTable: "StocktakeSessions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_StocktakeCounts_ProductId",
                table: "StocktakeCounts",
                column: "ProductId");

            migrationBuilder.CreateIndex(
                name: "IX_StocktakeCounts_StocktakeSessionId",
                table: "StocktakeCounts",
                column: "StocktakeSessionId");

            migrationBuilder.CreateIndex(
                name: "IX_StocktakeCounts_StocktakeSessionId_ProductId",
                table: "StocktakeCounts",
                columns: new[] { "StocktakeSessionId", "ProductId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_StocktakeSessions_SessionNo",
                table: "StocktakeSessions",
                column: "SessionNo");

            migrationBuilder.CreateIndex(
                name: "IX_StocktakeSessions_Status",
                table: "StocktakeSessions",
                column: "Status");

            migrationBuilder.CreateIndex(
                name: "IX_StocktakeSessions_WarehouseId",
                table: "StocktakeSessions",
                column: "WarehouseId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "StocktakeCounts");

            migrationBuilder.DropTable(
                name: "StocktakeSessions");
        }
    }
}
