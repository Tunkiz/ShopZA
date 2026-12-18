using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ShopZa.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AdminMfaReplayProtection : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "CodeReplayUntil",
                schema: "identity",
                table: "AdminAuthenticationStates",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ProtectedLastCode",
                schema: "identity",
                table: "AdminAuthenticationStates",
                type: "text",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "CodeReplayUntil",
                schema: "identity",
                table: "AdminAuthenticationStates");

            migrationBuilder.DropColumn(
                name: "ProtectedLastCode",
                schema: "identity",
                table: "AdminAuthenticationStates");
        }
    }
}
