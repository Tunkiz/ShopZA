using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ShopZa.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class CustomerSessionMetadata : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "IssuedAt",
                schema: "identity",
                table: "CustomerSessions",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Portal",
                schema: "identity",
                table: "CustomerSessions",
                type: "character varying(20)",
                maxLength: 20,
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "UserId",
                schema: "identity",
                table: "CustomerSessions",
                type: "uuid",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_CustomerSessions_UserId_Portal",
                schema: "identity",
                table: "CustomerSessions",
                columns: new[] { "UserId", "Portal" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_CustomerSessions_UserId_Portal",
                schema: "identity",
                table: "CustomerSessions");

            migrationBuilder.DropColumn(
                name: "IssuedAt",
                schema: "identity",
                table: "CustomerSessions");

            migrationBuilder.DropColumn(
                name: "Portal",
                schema: "identity",
                table: "CustomerSessions");

            migrationBuilder.DropColumn(
                name: "UserId",
                schema: "identity",
                table: "CustomerSessions");
        }
    }
}
