using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace NutriStock.Infrastructure.Migrations
{
    /// <summary>
    /// Sprint 5A — adds the two columns the monthly Z-Report needs:
    ///
    ///   • StockBatches.PurchasePrice          — what we paid per unit when the
    ///                                            batch was received. Powers
    ///                                            'Ne aldık?' on the report.
    ///
    ///   • Transactions.UnitPriceAtTransaction — snapshot of unit price at the
    ///                                            instant a transaction was
    ///                                            recorded. Required so that
    ///                                            editing a product's price
    ///                                            later doesn't retroactively
    ///                                            change a closed month's
    ///                                            'Ne harcadık?' total.
    ///
    /// Both default to 0 so existing rows stay valid without a manual backfill.
    /// </summary>
    public partial class AddPurchasePriceAndTransactionPrice : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<decimal>(
                name: "PurchasePrice",
                table: "StockBatches",
                type: "numeric",
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<decimal>(
                name: "UnitPriceAtTransaction",
                table: "Transactions",
                type: "numeric",
                nullable: false,
                defaultValue: 0m);
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "UnitPriceAtTransaction",
                table: "Transactions");

            migrationBuilder.DropColumn(
                name: "PurchasePrice",
                table: "StockBatches");
        }
    }
}
