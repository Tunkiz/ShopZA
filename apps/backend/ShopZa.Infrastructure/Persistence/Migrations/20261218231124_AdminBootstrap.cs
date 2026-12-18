using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace ShopZa.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AdminBootstrap : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "AdminBootstrap",
                schema: "identity",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false),
                    UserId = table.Column<Guid>(type: "uuid", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AdminBootstrap", x => x.Id);
                    table.CheckConstraint("CK_AdminBootstrap_Singleton", "\"Id\" = 1");
                });

            migrationBuilder.CreateTable(
                name: "AdminSecurityEvents",
                schema: "identity",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    ActorId = table.Column<Guid>(type: "uuid", nullable: false),
                    Event = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AdminSecurityEvents", x => x.Id);
                });

            migrationBuilder.InsertData(
                schema: "identity",
                table: "Roles",
                columns: new[] { "Id", "ConcurrencyStamp", "Name", "NormalizedName" },
                values: new object[,]
                {
                    { new Guid("019b3f00-0000-7000-8000-000000000005"), "019b3f00-0000-7000-8000-000000000006", "Administrator", "ADMINISTRATOR" },
                    { new Guid("019b3f00-0000-7000-8000-000000000007"), "019b3f00-0000-7000-8000-000000000008", "SuperAdministrator", "SUPERADMINISTRATOR" }
                });

            migrationBuilder.CreateIndex(
                name: "IX_AdminSecurityEvents_CreatedAt",
                schema: "identity",
                table: "AdminSecurityEvents",
                column: "CreatedAt");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "AdminBootstrap",
                schema: "identity");

            migrationBuilder.DropTable(
                name: "AdminSecurityEvents",
                schema: "identity");

            migrationBuilder.DeleteData(
                schema: "identity",
                table: "Roles",
                keyColumn: "Id",
                keyValue: new Guid("019b3f00-0000-7000-8000-000000000005"));

            migrationBuilder.DeleteData(
                schema: "identity",
                table: "Roles",
                keyColumn: "Id",
                keyValue: new Guid("019b3f00-0000-7000-8000-000000000007"));
        }
    }
}
