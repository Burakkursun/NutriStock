using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace NutriStock.Infrastructure.Migrations
{
    /// <summary>
    /// Sprint 11 — three optional issue-tracking columns on Transactions:
    /// Recipient (Alan kişi), Requester (İsteyen formen), DestinationZone
    /// (Kullanılan Bölge). All nullable; existing rows untouched.
    /// </summary>
    public partial class AddRecipientFieldsToTransaction : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "Recipient",
                table: "Transactions",
                type: "character varying(128)",
                maxLength: 128,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Requester",
                table: "Transactions",
                type: "character varying(128)",
                maxLength: 128,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "DestinationZone",
                table: "Transactions",
                type: "character varying(128)",
                maxLength: 128,
                nullable: true);

            // Quick-filter by zone (e.g. "show me everything that went to BODRUM
            // this month") is the most expensive aggregate against Transactions;
            // single-column index keeps it under 50 ms even at 1M rows.
            migrationBuilder.CreateIndex(
                name: "IX_Transactions_DestinationZone",
                table: "Transactions",
                column: "DestinationZone");
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(name: "IX_Transactions_DestinationZone", table: "Transactions");
            migrationBuilder.DropColumn(name: "DestinationZone", table: "Transactions");
            migrationBuilder.DropColumn(name: "Requester",       table: "Transactions");
            migrationBuilder.DropColumn(name: "Recipient",       table: "Transactions");
        }
    }
}
