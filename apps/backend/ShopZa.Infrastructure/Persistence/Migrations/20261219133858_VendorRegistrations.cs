using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ShopZa.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class VendorRegistrations : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "VendorRegistrations",
                schema: "identity",
                columns: table => new
                {
                    UserId = table.Column<Guid>(type: "uuid", nullable: false),
                    TermsUrl = table.Column<string>(type: "character varying(2048)", maxLength: 2048, nullable: false),
                    TermsVersion = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    PrivacyUrl = table.Column<string>(type: "character varying(2048)", maxLength: 2048, nullable: false),
                    PrivacyVersion = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    ConsentText = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: false),
                    ConsentVersion = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    AcceptedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_VendorRegistrations", x => x.UserId);
                    table.ForeignKey(
                        name: "FK_VendorRegistrations_Users_UserId",
                        column: x => x.UserId,
                        principalSchema: "identity",
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "VendorRegistrations",
                schema: "identity");
        }
    }
}
