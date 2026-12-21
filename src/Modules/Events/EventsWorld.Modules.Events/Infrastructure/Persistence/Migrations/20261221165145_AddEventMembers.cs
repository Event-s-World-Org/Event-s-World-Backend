using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace EventsWorld.Modules.Events.Infrastructure.Persistence.Migrations
{
    /// <summary>
    /// Creates <c>events.event_members</c>, read by every event-scoped authorization check (ADR-0004).
    /// The foreign key to <c>events.events</c> is added with that table; the one to
    /// <c>accounts.users</c> is raw SQL because it crosses module schemas (the Accounts migrations
    /// run first).
    /// </summary>
    public partial class AddEventMembers : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(
                name: "events");

            migrationBuilder.CreateTable(
                name: "event_members",
                schema: "events",
                columns: table => new
                {
                    event_id = table.Column<Guid>(type: "uuid", nullable: false),
                    user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    role = table.Column<string>(type: "text", nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_event_members", x => new { x.event_id, x.user_id });
                    table.CheckConstraint("ck_event_members_role", "role IN ('organizer', 'co_admin')");
                });

            migrationBuilder.Sql("""
                ALTER TABLE events.event_members
                    ADD CONSTRAINT fk_event_members_users_user_id
                    FOREIGN KEY (user_id) REFERENCES accounts.users (id) ON DELETE RESTRICT;
                """);

            migrationBuilder.CreateIndex(
                name: "ix_event_members_user_id",
                schema: "events",
                table: "event_members",
                column: "user_id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "event_members",
                schema: "events");
        }
    }
}
