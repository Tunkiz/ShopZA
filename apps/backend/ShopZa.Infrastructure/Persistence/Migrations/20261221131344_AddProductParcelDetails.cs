using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ShopZa.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddProductParcelDetails : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "CollectionOnly",
                schema: "catalogue",
                table: "Products",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<decimal>(
                name: "PackedHeightCm",
                schema: "catalogue",
                table: "Products",
                type: "numeric(8,2)",
                precision: 8,
                scale: 2,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "PackedLengthCm",
                schema: "catalogue",
                table: "Products",
                type: "numeric(8,2)",
                precision: 8,
                scale: 2,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "PackedWidthCm",
                schema: "catalogue",
                table: "Products",
                type: "numeric(8,2)",
                precision: 8,
                scale: 2,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "WeightKg",
                schema: "catalogue",
                table: "Products",
                type: "numeric(8,3)",
                precision: 8,
                scale: 3,
                nullable: true);

            migrationBuilder.AddCheckConstraint(
                name: "CK_Products_PackedHeightCm",
                schema: "catalogue",
                table: "Products",
                sql: "\"PackedHeightCm\" IS NULL OR (\"PackedHeightCm\" >= 0.01 AND \"PackedHeightCm\" <= 120)");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Products_PackedLengthCm",
                schema: "catalogue",
                table: "Products",
                sql: "\"PackedLengthCm\" IS NULL OR (\"PackedLengthCm\" >= 0.01 AND \"PackedLengthCm\" <= 120)");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Products_PackedWidthCm",
                schema: "catalogue",
                table: "Products",
                sql: "\"PackedWidthCm\" IS NULL OR (\"PackedWidthCm\" >= 0.01 AND \"PackedWidthCm\" <= 120)");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Products_WeightKg",
                schema: "catalogue",
                table: "Products",
                sql: "\"WeightKg\" IS NULL OR (\"WeightKg\" >= 0.001 AND \"WeightKg\" <= 30)");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_Products_PackedHeightCm",
                schema: "catalogue",
                table: "Products");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Products_PackedLengthCm",
                schema: "catalogue",
                table: "Products");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Products_PackedWidthCm",
                schema: "catalogue",
                table: "Products");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Products_WeightKg",
                schema: "catalogue",
                table: "Products");

            migrationBuilder.DropColumn(
                name: "CollectionOnly",
                schema: "catalogue",
                table: "Products");

            migrationBuilder.DropColumn(
                name: "PackedHeightCm",
                schema: "catalogue",
                table: "Products");

            migrationBuilder.DropColumn(
                name: "PackedLengthCm",
                schema: "catalogue",
                table: "Products");

            migrationBuilder.DropColumn(
                name: "PackedWidthCm",
                schema: "catalogue",
                table: "Products");

            migrationBuilder.DropColumn(
                name: "WeightKg",
                schema: "catalogue",
                table: "Products");
        }
    }
}
