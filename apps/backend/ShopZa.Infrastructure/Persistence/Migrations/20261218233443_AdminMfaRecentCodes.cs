using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ShopZa.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AdminMfaRecentCodes : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.RenameColumn(
                name: "ProtectedLastCode",
                schema: "identity",
                table: "AdminAuthenticationStates",
                newName: "ProtectedRecentCodes");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.RenameColumn(
                name: "ProtectedRecentCodes",
                schema: "identity",
                table: "AdminAuthenticationStates",
                newName: "ProtectedLastCode");
        }
    }
}
