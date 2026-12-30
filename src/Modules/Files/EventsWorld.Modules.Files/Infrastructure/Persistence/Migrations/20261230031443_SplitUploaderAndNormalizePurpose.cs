using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace EventsWorld.Modules.Files.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class SplitUploaderAndNormalizePurpose : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.RenameColumn(
                name: "uploader_id",
                schema: "files",
                table: "stored_files",
                newName: "uploaded_by_user_id");

            migrationBuilder.AddColumn<Guid>(
                name: "uploaded_by_registration_id",
                schema: "files",
                table: "stored_files",
                type: "uuid",
                nullable: true);

            // Existing rows keep their meaning: only the way the purpose is written changes.
            migrationBuilder.Sql("""
                UPDATE files.stored_files
                SET purpose = CASE purpose
                    WHEN 'EventCover' THEN 'event_cover'
                    WHEN 'PaymentQr' THEN 'payment_qr'
                    WHEN 'PaymentVoucher' THEN 'payment_voucher'
                    WHEN 'RefundProof' THEN 'refund_proof'
                    ELSE purpose
                END;
                """);

            migrationBuilder.AddCheckConstraint(
                name: "ck_stored_files_purpose",
                schema: "files",
                table: "stored_files",
                sql: "purpose IN ('event_cover', 'payment_qr', 'payment_voucher', 'refund_proof')");

            migrationBuilder.AddCheckConstraint(
                name: "ck_stored_files_single_uploader",
                schema: "files",
                table: "stored_files",
                sql: "uploaded_by_user_id IS NULL OR uploaded_by_registration_id IS NULL");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "ck_stored_files_purpose",
                schema: "files",
                table: "stored_files");

            migrationBuilder.DropCheckConstraint(
                name: "ck_stored_files_single_uploader",
                schema: "files",
                table: "stored_files");

            migrationBuilder.Sql("""
                UPDATE files.stored_files
                SET purpose = CASE purpose
                    WHEN 'event_cover' THEN 'EventCover'
                    WHEN 'payment_qr' THEN 'PaymentQr'
                    WHEN 'payment_voucher' THEN 'PaymentVoucher'
                    WHEN 'refund_proof' THEN 'RefundProof'
                    ELSE purpose
                END;
                """);

            migrationBuilder.DropColumn(
                name: "uploaded_by_registration_id",
                schema: "files",
                table: "stored_files");

            migrationBuilder.RenameColumn(
                name: "uploaded_by_user_id",
                schema: "files",
                table: "stored_files",
                newName: "uploader_id");
        }
    }
}
