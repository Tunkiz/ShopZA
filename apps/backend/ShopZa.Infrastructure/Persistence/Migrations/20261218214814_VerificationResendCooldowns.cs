using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ShopZa.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class VerificationResendCooldowns : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "VerificationResendCooldowns",
                schema: "identity",
                columns: table => new
                {
                    EmailKey = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    NextAllowedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_VerificationResendCooldowns", x => x.EmailKey);
                });

            migrationBuilder.CreateIndex(
                name: "IX_VerificationResendCooldowns_NextAllowedAt",
                schema: "identity",
                table: "VerificationResendCooldowns",
                column: "NextAllowedAt");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "VerificationResendCooldowns",
                schema: "identity");
        }
    }
}
