using System;
using EventsWorld.Shared.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace EventsWorld.Modules.Payments.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddLedger : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(
                name: "payments");

            migrationBuilder.CreateTable(
                name: "ledger_accounts",
                schema: "payments",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    event_id = table.Column<Guid>(type: "uuid", nullable: false),
                    type = table.Column<string>(type: "text", nullable: false),
                    method = table.Column<string>(type: "text", nullable: true),
                    currency = table.Column<string>(type: "char(3)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_ledger_accounts", x => x.id);
                    table.CheckConstraint("ck_ledger_accounts_currency", "currency ~ '^[A-Z]{3}$'");
                    table.CheckConstraint("ck_ledger_accounts_method", "(type = 'organizer_cash' AND method IS NOT NULL AND method IN ('qr', 'cash')) OR (type <> 'organizer_cash' AND method IS NULL)");
                    table.CheckConstraint("ck_ledger_accounts_type", "type IN ('organizer_cash', 'registration_revenue', 'refunds_payable', 'platform_fees')");
                });

            migrationBuilder.CreateTable(
                name: "ledger_transactions",
                schema: "payments",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    type = table.Column<string>(type: "text", nullable: false),
                    event_id = table.Column<Guid>(type: "uuid", nullable: false),
                    registration_id = table.Column<Guid>(type: "uuid", nullable: false),
                    payment_submission_id = table.Column<Guid>(type: "uuid", nullable: true),
                    reversed_transaction_id = table.Column<Guid>(type: "uuid", nullable: true),
                    reason = table.Column<string>(type: "text", nullable: true),
                    actor_user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    occurred_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    entry_count = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_ledger_transactions", x => x.id);
                    table.CheckConstraint("ck_ledger_transactions_entry_count", "entry_count >= 2");
                    table.CheckConstraint("ck_ledger_transactions_payment", "type <> 'payment_approved' OR payment_submission_id IS NOT NULL");
                    table.CheckConstraint("ck_ledger_transactions_reversal", "(type = 'reversal') = (reversed_transaction_id IS NOT NULL)");
                    table.CheckConstraint("ck_ledger_transactions_reversal_reason", "type <> 'reversal' OR (reason IS NOT NULL AND btrim(reason) <> '')");
                    table.CheckConstraint("ck_ledger_transactions_type", "type IN ('payment_approved', 'reversal', 'refund_pending', 'refund_paid')");
                    table.ForeignKey(
                        name: "fk_ledger_transactions_ledger_transactions_reversed_transactio",
                        column: x => x.reversed_transaction_id,
                        principalSchema: "payments",
                        principalTable: "ledger_transactions",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "ledger_entries",
                schema: "payments",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    transaction_id = table.Column<Guid>(type: "uuid", nullable: false),
                    account_id = table.Column<Guid>(type: "uuid", nullable: false),
                    registration_id = table.Column<Guid>(type: "uuid", nullable: false),
                    amount = table.Column<decimal>(type: "numeric(12,2)", precision: 12, scale: 2, nullable: false),
                    currency = table.Column<string>(type: "char(3)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_ledger_entries", x => x.id);
                    table.CheckConstraint("ck_ledger_entries_amount", "amount <> 0");
                    table.ForeignKey(
                        name: "fk_ledger_entries_ledger_accounts_account_id",
                        column: x => x.account_id,
                        principalSchema: "payments",
                        principalTable: "ledger_accounts",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_ledger_entries_ledger_transactions_transaction_id",
                        column: x => x.transaction_id,
                        principalSchema: "payments",
                        principalTable: "ledger_transactions",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "ix_ledger_accounts_event_id_type_method_currency",
                schema: "payments",
                table: "ledger_accounts",
                columns: new[] { "event_id", "type", "method", "currency" },
                unique: true)
                .Annotation("Npgsql:NullsDistinct", false);

            migrationBuilder.CreateIndex(
                name: "ix_ledger_entries_account_id",
                schema: "payments",
                table: "ledger_entries",
                column: "account_id");

            migrationBuilder.CreateIndex(
                name: "ix_ledger_entries_registration_id",
                schema: "payments",
                table: "ledger_entries",
                column: "registration_id");

            migrationBuilder.CreateIndex(
                name: "ix_ledger_entries_transaction_id",
                schema: "payments",
                table: "ledger_entries",
                column: "transaction_id");

            migrationBuilder.CreateIndex(
                name: "ix_ledger_transactions_event_id_occurred_at",
                schema: "payments",
                table: "ledger_transactions",
                columns: new[] { "event_id", "occurred_at" });

            migrationBuilder.CreateIndex(
                name: "ix_ledger_transactions_payment_submission_id",
                schema: "payments",
                table: "ledger_transactions",
                column: "payment_submission_id",
                unique: true,
                filter: "type = 'payment_approved'");

            migrationBuilder.CreateIndex(
                name: "ix_ledger_transactions_registration_id",
                schema: "payments",
                table: "ledger_transactions",
                column: "registration_id");

            migrationBuilder.CreateIndex(
                name: "ix_ledger_transactions_reversed_transaction_id",
                schema: "payments",
                table: "ledger_transactions",
                column: "reversed_transaction_id",
                unique: true);

            CreateBalancesView(migrationBuilder);
            CreateConsistencyTriggers(migrationBuilder);

            migrationBuilder.MakeAppendOnly("payments", "ledger_accounts");
            migrationBuilder.MakeAppendOnly("payments", "ledger_transactions");
            migrationBuilder.MakeAppendOnly("payments", "ledger_entries");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("DROP VIEW payments.account_balances;");

            migrationBuilder.DropTable(
                name: "ledger_entries",
                schema: "payments");

            migrationBuilder.DropTable(
                name: "ledger_accounts",
                schema: "payments");

            migrationBuilder.DropTable(
                name: "ledger_transactions",
                schema: "payments");

            migrationBuilder.Sql("DROP FUNCTION payments.check_ledger_transaction();");
            migrationBuilder.Sql("DROP FUNCTION payments.reject_change();");
        }

        /// <summary>Balances are always computed: no table stores one.</summary>
        private static void CreateBalancesView(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                CREATE VIEW payments.account_balances WITH (security_invoker = true) AS
                SELECT a.id AS account_id,
                       a.event_id,
                       a.type,
                       a.method,
                       a.currency,
                       COALESCE(sum(e.amount), 0) AS balance
                FROM payments.ledger_accounts a
                LEFT JOIN payments.ledger_entries e ON e.account_id = a.id
                GROUP BY a.id;
                """);
            migrationBuilder.Sql("REVOKE INSERT, UPDATE, DELETE ON payments.account_balances FROM ew_app;");
        }

        /// <summary>
        /// Checks every new transaction when it is committed, once all its entries are there. It also
        /// runs for each entry, so nobody can add entries to a transaction recorded earlier.
        /// </summary>
        private static void CreateConsistencyTriggers(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                CREATE FUNCTION payments.check_ledger_transaction() RETURNS trigger
                LANGUAGE plpgsql SET search_path = '' AS $$
                DECLARE
                    recorded payments.ledger_transactions;
                    original payments.ledger_transactions;
                BEGIN
                    IF TG_TABLE_NAME = 'ledger_entries' THEN
                        SELECT * INTO recorded FROM payments.ledger_transactions WHERE id = NEW.transaction_id;
                    ELSE
                        recorded := NEW;
                    END IF;

                    IF (SELECT count(*) FROM payments.ledger_entries WHERE transaction_id = recorded.id)
                        <> recorded.entry_count THEN
                        RAISE EXCEPTION 'Ledger transaction % does not have its % entries.', recorded.id, recorded.entry_count
                            USING ERRCODE = 'check_violation', CONSTRAINT = 'ledger_transaction_complete';
                    END IF;

                    IF EXISTS (
                        SELECT FROM payments.ledger_entries
                        WHERE transaction_id = recorded.id
                        GROUP BY currency
                        HAVING sum(amount) <> 0) THEN
                        RAISE EXCEPTION 'The entries of ledger transaction % do not sum to zero.', recorded.id
                            USING ERRCODE = 'check_violation', CONSTRAINT = 'ledger_transaction_balanced';
                    END IF;

                    IF EXISTS (
                        SELECT FROM payments.ledger_entries e
                        JOIN payments.ledger_accounts a ON a.id = e.account_id
                        WHERE e.transaction_id = recorded.id
                          AND (e.currency <> a.currency
                               OR a.event_id <> recorded.event_id
                               OR e.registration_id <> recorded.registration_id)) THEN
                        RAISE EXCEPTION 'An entry of ledger transaction % has another currency, event or registration.', recorded.id
                            USING ERRCODE = 'check_violation', CONSTRAINT = 'ledger_transaction_consistent';
                    END IF;

                    IF recorded.type = 'reversal' THEN
                        SELECT * INTO original FROM payments.ledger_transactions
                        WHERE id = recorded.reversed_transaction_id;

                        IF original.type = 'reversal'
                            OR original.entry_count <> recorded.entry_count
                            OR EXISTS (
                                SELECT account_id, registration_id, currency, amount
                                FROM payments.ledger_entries WHERE transaction_id = original.id
                                EXCEPT ALL
                                SELECT account_id, registration_id, currency, -amount
                                FROM payments.ledger_entries WHERE transaction_id = recorded.id) THEN
                            RAISE EXCEPTION 'Ledger transaction % is not the exact reversal of %.', recorded.id, original.id
                                USING ERRCODE = 'check_violation', CONSTRAINT = 'ledger_reversal_exact';
                        END IF;
                    END IF;

                    RETURN NULL;
                END
                $$;
                """);

            foreach (var table in new[] { "ledger_transactions", "ledger_entries" })
            {
                migrationBuilder.Sql($"""
                    CREATE CONSTRAINT TRIGGER check_transaction
                    AFTER INSERT ON payments.{table}
                    DEFERRABLE INITIALLY DEFERRED
                    FOR EACH ROW EXECUTE FUNCTION payments.check_ledger_transaction();
                    """);
            }
        }
    }
}
