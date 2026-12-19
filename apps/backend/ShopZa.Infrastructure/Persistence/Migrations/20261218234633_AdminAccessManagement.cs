using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ShopZa.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AdminAccessManagement : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "AdminAccessDisabled",
                schema: "identity",
                table: "Users",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<int>(
                name: "AdminAccessVersion",
                schema: "identity",
                table: "Users",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<string>(
                name: "Reason",
                schema: "identity",
                table: "AdminSecurityEvents",
                type: "character varying(1000)",
                maxLength: 1000,
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "TargetId",
                schema: "identity",
                table: "AdminSecurityEvents",
                type: "uuid",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "AdminAccessDisabled",
                schema: "identity",
                table: "Users");

            migrationBuilder.DropColumn(
                name: "AdminAccessVersion",
                schema: "identity",
                table: "Users");

            migrationBuilder.DropColumn(
                name: "Reason",
                schema: "identity",
                table: "AdminSecurityEvents");

            migrationBuilder.DropColumn(
                name: "TargetId",
                schema: "identity",
                table: "AdminSecurityEvents");
        }
    }
}
