using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace NutriStock.Infrastructure.Migrations
{
    /// <summary>
    /// Sprint 8 — adds seven optional catalogue fields to Product so that
    /// industrial / mechanical / hardware customers can store the data they
    /// already track in their existing Excel sheets (SKU, brand, category,
    /// subcategory, material type, specification, description).
    ///
    /// All columns are nullable so existing rows are untouched and the change
    /// is non-breaking for clients that omit the new fields. Each column has
    /// a reasonable maxLength so PostgreSQL keeps a compact storage layout
    /// and indexes (added later) stay small.
    /// </summary>
    public partial class AddMechanicalFieldsToProduct : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "Sku",
                table: "Products",
                type: "character varying(64)",
                maxLength: 64,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Brand",
                table: "Products",
                type: "character varying(128)",
                maxLength: 128,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Category",
                table: "Products",
                type: "character varying(128)",
                maxLength: 128,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Subcategory",
                table: "Products",
                type: "character varying(128)",
                maxLength: 128,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "MaterialType",
                table: "Products",
                type: "character varying(128)",
                maxLength: 128,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Specification",
                table: "Products",
                type: "character varying(128)",
                maxLength: 128,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Description",
                table: "Products",
                type: "character varying(1000)",
                maxLength: 1000,
                nullable: true);

            // Speed up filter-by-category queries (used by the Inventory chip
            // row and the upcoming category dashboard).
            migrationBuilder.CreateIndex(
                name: "IX_Products_Category",
                table: "Products",
                column: "Category");

            // Sku is used to look up a product when an irsaliye is keyed in
            // by hand; index lets the lookup be O(log n) on 50k+ rows.
            migrationBuilder.CreateIndex(
                name: "IX_Products_Sku",
                table: "Products",
                column: "Sku");
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(name: "IX_Products_Sku",      table: "Products");
            migrationBuilder.DropIndex(name: "IX_Products_Category", table: "Products");

            migrationBuilder.DropColumn(name: "Description",   table: "Products");
            migrationBuilder.DropColumn(name: "Specification", table: "Products");
            migrationBuilder.DropColumn(name: "MaterialType",  table: "Products");
            migrationBuilder.DropColumn(name: "Subcategory",   table: "Products");
            migrationBuilder.DropColumn(name: "Category",      table: "Products");
            migrationBuilder.DropColumn(name: "Brand",         table: "Products");
            migrationBuilder.DropColumn(name: "Sku",           table: "Products");
        }
    }
}
