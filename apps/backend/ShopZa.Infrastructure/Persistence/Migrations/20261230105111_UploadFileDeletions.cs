using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ShopZa.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class UploadFileDeletions : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "UploadFileDeletions",
                schema: "platform",
                columns: table => new
                {
                    Area = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    StorageReference = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_UploadFileDeletions", x => new { x.Area, x.StorageReference });
                });

            migrationBuilder.CreateIndex(
                name: "IX_UploadFileDeletions_CreatedAt",
                schema: "platform",
                table: "UploadFileDeletions",
                column: "CreatedAt");

            migrationBuilder.Sql("""
                CREATE FUNCTION platform.queue_upload_file_deletion() RETURNS trigger
                LANGUAGE plpgsql AS $$
                BEGIN
                    PERFORM pg_advisory_xact_lock_shared(831749105);
                    IF TG_OP = 'UPDATE' THEN
                        IF OLD."StorageReference" IS NOT DISTINCT FROM NEW."StorageReference" THEN
                            RETURN NULL;
                        END IF;
                    END IF;
                    INSERT INTO platform."UploadFileDeletions" ("Area", "StorageReference", "CreatedAt")
                    VALUES (TG_ARGV[0], OLD."StorageReference", CURRENT_TIMESTAMP)
                    ON CONFLICT ("Area", "StorageReference") DO NOTHING;
                    RETURN NULL;
                END;
                $$;
                CREATE TRIGGER product_image_file_deletion
                    AFTER DELETE OR UPDATE OF "StorageReference" ON catalogue."ProductImages"
                    FOR EACH ROW EXECUTE FUNCTION platform.queue_upload_file_deletion('ProductImages');
                CREATE TRIGGER vendor_document_file_deletion
                    AFTER DELETE OR UPDATE OF "StorageReference" ON vendors."VendorDocuments"
                    FOR EACH ROW EXECUTE FUNCTION platform.queue_upload_file_deletion('VendorDocuments');
                CREATE TRIGGER pending_upload_file_deletion
                    AFTER DELETE OR UPDATE OF "StorageReference" ON platform."PendingUploads"
                    FOR EACH ROW EXECUTE FUNCTION platform.queue_upload_file_deletion('Quarantine');
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                DROP TRIGGER pending_upload_file_deletion ON platform."PendingUploads";
                DROP TRIGGER vendor_document_file_deletion ON vendors."VendorDocuments";
                DROP TRIGGER product_image_file_deletion ON catalogue."ProductImages";
                DROP FUNCTION platform.queue_upload_file_deletion();
                """);
            migrationBuilder.DropTable(
                name: "UploadFileDeletions",
                schema: "platform");
        }
    }
}
