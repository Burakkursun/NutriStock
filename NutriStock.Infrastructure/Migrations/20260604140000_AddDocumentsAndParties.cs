using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace NutriStock.Infrastructure.Migrations
{
    /// <summary>
    /// Sprint 10 — three new tables: Parties (suppliers/customers),
    /// Documents (irsaliye / sale / return / adjustment headers) and
    /// DocumentLines (per-product rows on a document).
    ///
    /// Documents -> Parties      : SetNull on Party delete.
    /// DocumentLines -> Documents: Cascade on Document delete.
    /// DocumentLines -> Products : Restrict — never drop a Product just
    ///                             because someone deleted an old irsaliye.
    /// </summary>
    public partial class AddDocumentsAndParties : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "Parties",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Name = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: false),
                    PartyType = table.Column<int>(type: "integer", nullable: false),
                    TaxNo = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: true),
                    Phone = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true),
                    Email = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: true),
                    Address = table.Column<string>(type: "character varying(512)", maxLength: 512, nullable: true),
                    City = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: true),
                    Notes = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    IsActive = table.Column<bool>(type: "boolean", nullable: false, defaultValue: true),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Parties", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Documents",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    DocumentType = table.Column<int>(type: "integer", nullable: false),
                    DocumentNo = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false, defaultValue: ""),
                    PartyId = table.Column<Guid>(type: "uuid", nullable: true),
                    DocumentDate = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    TotalQuantity = table.Column<decimal>(type: "numeric", nullable: false, defaultValue: 0m),
                    TotalAmount = table.Column<decimal>(type: "numeric", nullable: false, defaultValue: 0m),
                    Notes = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    CreatedByUserId = table.Column<Guid>(type: "uuid", nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Documents", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Documents_Parties_PartyId",
                        column: x => x.PartyId,
                        principalTable: "Parties",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                });

            migrationBuilder.CreateTable(
                name: "DocumentLines",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    DocumentId = table.Column<Guid>(type: "uuid", nullable: false),
                    ProductId = table.Column<Guid>(type: "uuid", nullable: false),
                    Quantity = table.Column<decimal>(type: "numeric", nullable: false),
                    UnitPrice = table.Column<decimal>(type: "numeric", nullable: false, defaultValue: 0m),
                    LineTotal = table.Column<decimal>(type: "numeric", nullable: false, defaultValue: 0m),
                    Note = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_DocumentLines", x => x.Id);
                    table.ForeignKey(
                        name: "FK_DocumentLines_Documents_DocumentId",
                        column: x => x.DocumentId,
                        principalTable: "Documents",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_DocumentLines_Products_ProductId",
                        column: x => x.ProductId,
                        principalTable: "Products",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(name: "IX_Parties_Name",          table: "Parties",       column: "Name");
            migrationBuilder.CreateIndex(name: "IX_Documents_DocumentNo",   table: "Documents",     column: "DocumentNo");
            migrationBuilder.CreateIndex(name: "IX_Documents_DocumentDate", table: "Documents",     column: "DocumentDate");
            migrationBuilder.CreateIndex(name: "IX_Documents_PartyId",      table: "Documents",     column: "PartyId");
            migrationBuilder.CreateIndex(name: "IX_DocumentLines_DocumentId", table: "DocumentLines", column: "DocumentId");
            migrationBuilder.CreateIndex(name: "IX_DocumentLines_ProductId",  table: "DocumentLines", column: "ProductId");
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(name: "DocumentLines");
            migrationBuilder.DropTable(name: "Documents");
            migrationBuilder.DropTable(name: "Parties");
        }
    }
}
