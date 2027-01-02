-- Reunearme · database verification (TS-003, ADR-0002 deployment checklist).
-- Run after `migrate`, in the Supabase SQL Editor or with psql. Returns ONE table:
-- every row must show ok = true.

WITH module_schemas AS (
    SELECT n.nspname AS name, n.nspowner
    FROM pg_namespace n
    WHERE n.nspname IN ('accounts', 'events', 'registrations', 'payments',
                        'files', 'notifications', 'audit', 'legal')
),
append_only_tables (name) AS (
    VALUES ('payments.ledger_accounts'), ('payments.ledger_transactions'), ('payments.ledger_entries'), ('audit.audit_log')
),
checks (step, check_name, expected, actual) AS (
    SELECT 1, 'Module schemas owned by ew_migrator', 8,
           (SELECT count(*) FROM module_schemas WHERE pg_get_userbyid(nspowner) = 'ew_migrator')
    UNION ALL
    SELECT 2, 'Migration history tables (one per module)', 8,
           (SELECT count(*) FROM information_schema.tables t
            JOIN module_schemas s ON s.name = t.table_schema
            WHERE t.table_name = '__EFMigrationsHistory')
    UNION ALL
    SELECT 3, 'Module schemas usable by anon or authenticated', 0,
           (SELECT count(*) FROM module_schemas
            WHERE (EXISTS (SELECT FROM pg_roles WHERE rolname = 'anon')
                   AND has_schema_privilege('anon', name, 'USAGE'))
               OR (EXISTS (SELECT FROM pg_roles WHERE rolname = 'authenticated')
                   AND has_schema_privilege('authenticated', name, 'USAGE')))
    UNION ALL
    SELECT 4, 'Module schemas usable by ew_app', 8,
           (SELECT count(*) FROM module_schemas WHERE has_schema_privilege('ew_app', name, 'USAGE'))
    UNION ALL
    SELECT 5, 'Module schemas where ew_app can create objects', 0,
           (SELECT count(*) FROM module_schemas WHERE has_schema_privilege('ew_app', name, 'CREATE'))
    UNION ALL
    SELECT 6, 'Objects in the public schema', 0,
           (SELECT count(*) FROM pg_class c JOIN pg_namespace n ON n.oid = c.relnamespace
            WHERE n.nspname = 'public')
    UNION ALL
    SELECT 7, 'Extensions citext and pg_trgm', 2,
           (SELECT count(*) FROM pg_extension WHERE extname IN ('citext', 'pg_trgm'))
    UNION ALL
    SELECT 8, 'Append-only tables with their trigger enabled', 4,
           (SELECT count(*) FROM append_only_tables a
            JOIN pg_trigger t ON t.tgrelid = to_regclass(a.name)
            WHERE t.tgname = 'append_only' AND t.tgenabled = 'O')
    UNION ALL
    SELECT 9, 'Append-only tables that ew_app can change or delete from', 0,
           (SELECT count(*) FROM append_only_tables
            WHERE to_regclass(name) IS NOT NULL
              AND has_table_privilege('ew_app', to_regclass(name), 'UPDATE, DELETE, TRUNCATE'))
    UNION ALL
    SELECT 10, 'Ledger tables that check transactions on commit', 2,
           (SELECT count(*) FROM pg_trigger
            WHERE tgname = 'check_transaction' AND tgenabled = 'O' AND tgdeferrable AND tginitdeferred
              AND tgrelid IN (to_regclass('payments.ledger_transactions'), to_regclass('payments.ledger_entries')))
)
SELECT step, check_name, expected, actual, actual = expected AS ok
FROM checks
ORDER BY step;
