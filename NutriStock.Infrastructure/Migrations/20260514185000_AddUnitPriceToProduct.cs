using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace NutriStock.Infrastructure.Migrations
{
    /// <summary>
    /// Adds Product.UnitPrice (numeric, NOT NULL, default 0) so the Dashboard
    /// can compute Total Inventory Value = SUM(StockBatch.Quantity * Product.UnitPrice).
    /// The default of 0 keeps existing rows valid without manual backfill.
    /// </summary>
    public partial class AddUnitPriceToProduct : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<decimal>(
                name: "UnitPrice",
                table: "Products",
                type: "numeric",
                nullable: false,
                defaultValue: 0m);
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "UnitPrice",
                table: "Products");
        }
    }
}
