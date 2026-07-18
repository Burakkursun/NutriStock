using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace NutriStock.Infrastructure.Migrations
{
    /// <summary>
    /// Sprint 6 — adds Reason (enum int) + Note (nvarchar 500) to Transactions.
    /// Lets the bulk-adjust modal record WHY a movement happened (Sale / Return
    /// / Waste / Transfer / CountAdjust / Initial / Other) and an optional
    /// human-readable note ("Şantiye A'ya 52 adet").
    ///
    /// Existing rows get Reason = 0 (Sale) which matches the historical default
    /// for OUT-type Transactions; Note stays NULL.
    /// </summary>
    public partial class AddTransactionReasonAndNote : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "Reason",
                table: "Transactions",
                type: "integer",
                nullable: false,
                defaultValue: 0); // 0 = TransactionReason.Sale

            migrationBuilder.AddColumn<string>(
                name: "Note",
                table: "Transactions",
                type: "character varying(500)",
                maxLength: 500,
                nullable: true);
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(name: "Reason", table: "Transactions");
            migrationBuilder.DropColumn(name: "Note", table: "Transactions");
        }
    }
}
