using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace NutriStock.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class Faz4C_StockBatchLotNumber : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "LotNumber",
                table: "StockBatches",
                type: "character varying(40)",
                maxLength: 40,
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_StockBatches_LotNumber",
                table: "StockBatches",
                column: "LotNumber");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_StockBatches_LotNumber",
                table: "StockBatches");

            migrationBuilder.DropColumn(
                name: "LotNumber",
                table: "StockBatches");
        }
    }
}
