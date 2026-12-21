using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ShopZa.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class Phase6CheckoutQuotes : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(
                name: "deliveries");

            migrationBuilder.CreateTable(
                name: "CheckoutSessions",
                schema: "shopping",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    CustomerId = table.Column<Guid>(type: "uuid", nullable: true),
                    GuestTokenHash = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true),
                    CartId = table.Column<Guid>(type: "uuid", nullable: false),
                    CartSnapshot = table.Column<string>(type: "jsonb", nullable: false),
                    DeliveryAddressSnapshot = table.Column<string>(type: "jsonb", nullable: true),
                    QuoteTotals = table.Column<string>(type: "jsonb", nullable: false),
                    Status = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    QuoteExpiresAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CheckoutSessions", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "DeliveryQuotes",
                schema: "deliveries",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    CheckoutSessionId = table.Column<Guid>(type: "uuid", nullable: false),
                    StoreId = table.Column<Guid>(type: "uuid", nullable: false),
                    ProviderCode = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    Amount = table.Column<decimal>(type: "numeric(12,2)", precision: 12, scale: 2, nullable: true),
                    Currency = table.Column<string>(type: "character varying(3)", maxLength: 3, nullable: false),
                    Status = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    UnavailableReason = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                    ProviderQuoteReference = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    ExpiresAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_DeliveryQuotes", x => x.Id);
                    table.CheckConstraint("CK_DeliveryQuotes_Amount", "\"Amount\" IS NULL OR \"Amount\" >= 0");
                    table.ForeignKey(
                        name: "FK_DeliveryQuotes_CheckoutSessions_CheckoutSessionId",
                        column: x => x.CheckoutSessionId,
                        principalSchema: "shopping",
                        principalTable: "CheckoutSessions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_CheckoutSessions_CustomerId_CreatedAt",
                schema: "shopping",
                table: "CheckoutSessions",
                columns: new[] { "CustomerId", "CreatedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_CheckoutSessions_GuestTokenHash",
                schema: "shopping",
                table: "CheckoutSessions",
                column: "GuestTokenHash");

            migrationBuilder.CreateIndex(
                name: "IX_CheckoutSessions_QuoteExpiresAt",
                schema: "shopping",
                table: "CheckoutSessions",
                column: "QuoteExpiresAt");

            migrationBuilder.CreateIndex(
                name: "IX_DeliveryQuotes_CheckoutSessionId_StoreId",
                schema: "deliveries",
                table: "DeliveryQuotes",
                columns: new[] { "CheckoutSessionId", "StoreId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_DeliveryQuotes_ExpiresAt",
                schema: "deliveries",
                table: "DeliveryQuotes",
                column: "ExpiresAt");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "DeliveryQuotes",
                schema: "deliveries");

            migrationBuilder.DropTable(
                name: "CheckoutSessions",
                schema: "shopping");
        }
    }
}
