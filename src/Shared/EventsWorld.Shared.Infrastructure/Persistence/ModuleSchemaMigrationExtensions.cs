using Microsoft.EntityFrameworkCore.Migrations;

namespace EventsWorld.Shared.Infrastructure.Persistence;

/// <summary>Raw SQL shared by the module migrations (ADR-0002, database.md §5–6).</summary>
public static class ModuleSchemaMigrationExtensions
{
    /// <summary>
    /// Creates the module schema (owned by <c>ew_migrator</c>, who runs the migrations), gives
    /// <c>ew_app</c> data access to every future table and sequence in it, and removes any access
    /// from the Supabase Data API roles <c>anon</c> and <c>authenticated</c>.
    /// </summary>
    public static void SetUpModuleSchema(this MigrationBuilder migrationBuilder, string schema)
    {
        ArgumentNullException.ThrowIfNull(migrationBuilder);
        SqlIdentifier.EnsureValid(schema);

        migrationBuilder.EnsureSchema(schema);
        migrationBuilder.Sql($"REVOKE ALL ON SCHEMA {schema} FROM PUBLIC;");
        migrationBuilder.Sql($"GRANT USAGE ON SCHEMA {schema} TO ew_app;");
        migrationBuilder.Sql(
            $"ALTER DEFAULT PRIVILEGES IN SCHEMA {schema} GRANT SELECT, INSERT, UPDATE, DELETE ON TABLES TO ew_app;");
        migrationBuilder.Sql(
            $"ALTER DEFAULT PRIVILEGES IN SCHEMA {schema} GRANT USAGE, SELECT ON SEQUENCES TO ew_app;");

        // anon and authenticated only exist on Supabase (and in the local emulation).
        migrationBuilder.Sql($"""
            DO $$
            DECLARE
                api_role text;
            BEGIN
                FOREACH api_role IN ARRAY ARRAY['anon', 'authenticated'] LOOP
                    IF EXISTS (SELECT FROM pg_roles WHERE rolname = api_role) THEN
                        EXECUTE format('REVOKE ALL ON SCHEMA {schema} FROM %I', api_role);
                        EXECUTE format('REVOKE ALL ON ALL TABLES IN SCHEMA {schema} FROM %I', api_role);
                        EXECUTE format('REVOKE ALL ON ALL SEQUENCES IN SCHEMA {schema} FROM %I', api_role);
                        EXECUTE format('ALTER DEFAULT PRIVILEGES IN SCHEMA {schema} REVOKE ALL ON TABLES FROM %I', api_role);
                    END IF;
                END LOOP;
            END
            $$;
            """);
    }

    /// <summary>
    /// Makes a table append-only: <c>ew_app</c> keeps only <c>SELECT</c> and <c>INSERT</c>, and a
    /// trigger rejects <c>UPDATE</c>, <c>DELETE</c> and <c>TRUNCATE</c> for every role, including
    /// the owner. Call it after creating the table.
    /// </summary>
    public static void MakeAppendOnly(this MigrationBuilder migrationBuilder, string schema, string table)
    {
        ArgumentNullException.ThrowIfNull(migrationBuilder);
        SqlIdentifier.EnsureValid(schema);
        SqlIdentifier.EnsureValid(table);

        migrationBuilder.Sql($"""
            CREATE OR REPLACE FUNCTION {schema}.reject_change() RETURNS trigger
            LANGUAGE plpgsql SET search_path = '' AS $$
            BEGIN
                RAISE EXCEPTION '%.% is append-only: % is not allowed.', TG_TABLE_SCHEMA, TG_TABLE_NAME, TG_OP
                    USING ERRCODE = 'restrict_violation';
            END
            $$;
            """);
        migrationBuilder.Sql($"""
            CREATE TRIGGER append_only
            BEFORE UPDATE OR DELETE OR TRUNCATE ON {schema}.{table}
            FOR EACH STATEMENT EXECUTE FUNCTION {schema}.reject_change();
            """);
        migrationBuilder.Sql($"REVOKE UPDATE, DELETE, TRUNCATE ON {schema}.{table} FROM ew_app;");
    }

    /// <summary>
    /// Installs a trusted extension in the <c>extensions</c> schema, where Supabase keeps them
    /// (database.md §6: <c>citext</c>, <c>pg_trgm</c>).
    /// </summary>
    public static void EnsureExtension(this MigrationBuilder migrationBuilder, string extension)
    {
        ArgumentNullException.ThrowIfNull(migrationBuilder);
        SqlIdentifier.EnsureValid(extension);

        migrationBuilder.Sql($"CREATE EXTENSION IF NOT EXISTS {extension} WITH SCHEMA extensions;");
    }
}
