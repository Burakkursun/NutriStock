using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace NutriStock.Infrastructure.Migrations
{
    public partial class AddLocationWithDefault : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // 1. MinStockLevel kolonunu decimal'dan int'e çeviriyoruz
            migrationBuilder.AlterColumn<int>(
                name: "MinStockLevel",
                table: "Products",
                type: "integer",
                nullable: false,
                oldClrType: typeof(decimal),
                oldType: "numeric");

            // 2. Location kolonunu varsayılan "Genel" değeriyle ekliyoruz. 
            // Bu sayede veritabanı asla NULL hatası vermeyecek.
            migrationBuilder.AddColumn<string>(
                name: "Location",
                table: "Products",
                type: "text",
                nullable: false,
                defaultValue: "Genel");
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "Location",
                table: "Products");

            migrationBuilder.AlterColumn<decimal>(
                name: "MinStockLevel",
                table: "Products",
                type: "numeric",
                nullable: false,
                oldClrType: typeof(int),
                oldType: "integer");
        }
    }
}