using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace EventsWorld.Modules.Accounts.Infrastructure.Persistence.Migrations
{
    /// <summary>
    /// Creates <c>accounts.users</c> (database.md §3.1). The id is the Supabase user id; there is no
    /// foreign key to <c>auth.users</c> (Supabase does not allow it for tables owned by our roles).
    /// </summary>
    public partial class AddUsers : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(
                name: "accounts");

            migrationBuilder.AlterDatabase()
                .Annotation("Npgsql:PostgresExtension:citext", ",,");

            migrationBuilder.CreateTable(
                name: "users",
                schema: "accounts",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    first_names = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    last_names = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    email = table.Column<string>(type: "citext", nullable: false),
                    birth_date = table.Column<DateOnly>(type: "date", nullable: false),
                    global_role = table.Column<string>(type: "text", nullable: false, defaultValue: "user"),
                    status = table.Column<string>(type: "text", nullable: false, defaultValue: "active"),
                    suspension_reason = table.Column<string>(type: "text", nullable: true),
                    theme = table.Column<string>(type: "text", nullable: false, defaultValue: "system"),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()"),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_users", x => x.id);
                    table.CheckConstraint("ck_users_global_role", "global_role IN ('user', 'super_admin')");
                    table.CheckConstraint("ck_users_status", "status IN ('active', 'suspended')");
                    table.CheckConstraint("ck_users_suspension_reason", "status <> 'suspended' OR suspension_reason IS NOT NULL");
                    table.CheckConstraint("ck_users_theme", "theme IN ('light', 'dark', 'system')");
                });

            migrationBuilder.CreateIndex(
                name: "ix_users_email",
                schema: "accounts",
                table: "users",
                column: "email");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "users",
                schema: "accounts");

            // citext is shared by every module and installed by the bootstrap script: never dropped here.
        }
    }
}
