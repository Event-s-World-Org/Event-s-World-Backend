using EventsWorld.IntegrationTests.Infrastructure;
using Npgsql;

namespace EventsWorld.IntegrationTests.Payments;

/// <summary>
/// The rules PostgreSQL enforces on its own. Every test writes plain SQL, as a bug or a person with
/// access to the database would.
/// </summary>
[Collection(DatabaseTestGroup.Name)]
public sealed class LedgerDatabaseRulesTests(PostgresFixture database)
{
    private static readonly string[] LedgerTables = ["ledger_accounts", "ledger_transactions", "ledger_entries"];

    public static TheoryData<string> Changes
    {
        get
        {
            var changes = new TheoryData<string>();
            foreach (var table in LedgerTables)
            {
                changes.Add($"UPDATE payments.{table} SET id = id");
                changes.Add($"DELETE FROM payments.{table}");
                changes.Add($"TRUNCATE payments.{table} CASCADE");
            }

            return changes;
        }
    }

    [Theory]
    [MemberData(nameof(Changes))]
    public async Task AppRole_HasNoPermissionToChangeTheLedger(string sql)
    {
        await RecordPaymentAsync();

        var error = await FailsAsync(database.AppConnectionString, sql);

        Assert.Equal(PostgresErrorCodes.InsufficientPrivilege, error.SqlState);
    }

    [Theory]
    [MemberData(nameof(Changes))]
    public async Task NotEvenTheOwner_CanChangeTheLedger(string sql)
    {
        await RecordPaymentAsync();

        var error = await FailsAsync(database.MigratorConnectionString, sql);

        Assert.Equal(PostgresErrorCodes.RestrictViolation, error.SqlState);
    }

    [Fact]
    public async Task EntriesThatDoNotSumToZero_CannotBeCommitted()
    {
        var payment = new Sample();
        var error = await FailsAsync(
            payment.Accounts + payment.Transaction() + payment.Entry(payment.Cash, 120) + payment.Entry(payment.Revenue, -119.99m));

        Assert.Equal("ledger_transaction_balanced", error.ConstraintName);
    }

    [Fact]
    public async Task ATransactionWithoutItsEntries_CannotBeCommitted()
    {
        var payment = new Sample();
        var error = await FailsAsync(payment.Accounts + payment.Transaction());

        Assert.Equal("ledger_transaction_complete", error.ConstraintName);
    }

    [Fact]
    public async Task EntriesCannotBeAddedLater_EvenIfTheySumToZero()
    {
        var payment = await RecordPaymentAsync();

        var error = await FailsAsync(payment.Entry(payment.Cash, 5) + payment.Entry(payment.Revenue, -5));

        Assert.Equal("ledger_transaction_complete", error.ConstraintName);
    }

    [Fact]
    public async Task AnEntryInAnotherCurrency_CannotBeCommitted()
    {
        var payment = new Sample();
        var error = await FailsAsync(
            payment.Accounts + payment.Transaction()
            + payment.Entry(payment.Cash, 120, currency: "USD") + payment.Entry(payment.Revenue, -120, currency: "USD"));

        Assert.Equal("ledger_transaction_consistent", error.ConstraintName);
    }

    [Fact]
    public async Task AnEntryInTheAccountOfAnotherEvent_CannotBeCommitted()
    {
        var other = await RecordPaymentAsync();
        var payment = new Sample();

        var error = await FailsAsync(
            payment.Accounts + payment.Transaction()
            + payment.Entry(other.Cash, 120) + payment.Entry(payment.Revenue, -120));

        Assert.Equal("ledger_transaction_consistent", error.ConstraintName);
    }

    [Fact]
    public async Task AnEntryOfAnotherRegistration_CannotBeCommitted()
    {
        var payment = new Sample();
        var other = new Sample();

        var error = await FailsAsync(
            payment.Accounts + payment.Transaction()
            + payment.Entry(payment.Cash, 120, registration: other.Registration) + payment.Entry(payment.Revenue, -120));

        Assert.Equal("ledger_transaction_consistent", error.ConstraintName);
    }

    [Fact]
    public async Task ASecondReversal_Fails()
    {
        var payment = await RecordPaymentAsync();
        await ExecuteAsync(database.AppConnectionString, payment.Reversal());

        var error = await FailsAsync(payment.Reversal());

        Assert.Equal(PostgresErrorCodes.UniqueViolation, error.SqlState);
        Assert.Equal("ix_ledger_transactions_reversed_transaction_id", error.ConstraintName);
    }

    [Fact]
    public async Task ASecondApprovalOfTheSamePayment_Fails()
    {
        var payment = await RecordPaymentAsync();
        var again = payment with { TransactionId = Guid.CreateVersion7() };

        var error = await FailsAsync(
            again.Transaction() + again.Entry(again.Cash, 120) + again.Entry(again.Revenue, -120));

        Assert.Equal(PostgresErrorCodes.UniqueViolation, error.SqlState);
        Assert.Equal("ix_ledger_transactions_payment_submission_id", error.ConstraintName);
    }

    [Fact]
    public async Task APartialReversal_Fails()
    {
        var payment = await RecordPaymentAsync();

        var error = await FailsAsync(payment.Reversal(amount: 100));

        Assert.Equal("ledger_reversal_exact", error.ConstraintName);
    }

    [Fact]
    public async Task AReversalOfAReversal_Fails()
    {
        var payment = await RecordPaymentAsync();
        var reversalId = Guid.CreateVersion7();
        await ExecuteAsync(database.AppConnectionString, payment.Reversal(id: reversalId));

        var error = await FailsAsync(payment.Reversal(amount: -120, original: reversalId));

        Assert.Equal("ledger_reversal_exact", error.ConstraintName);
    }

    [Theory]
    [InlineData("NULL")]
    [InlineData("'  '")]
    public async Task AReversalWithoutAReason_Fails(string reason)
    {
        var payment = await RecordPaymentAsync();

        var error = await FailsAsync(payment.Reversal(reason: reason));

        Assert.Equal("ck_ledger_transactions_reversal_reason", error.ConstraintName);
    }

    [Fact]
    public async Task AnEventCannotHaveTheSameAccountTwice()
    {
        var payment = await RecordPaymentAsync();
        var duplicate = payment with { Cash = Guid.CreateVersion7(), Revenue = Guid.CreateVersion7() };

        var error = await FailsAsync(duplicate.Account(duplicate.Revenue, "'registration_revenue'", "NULL"));

        Assert.Equal(PostgresErrorCodes.UniqueViolation, error.SqlState);
    }

    [Theory]
    [InlineData("'organizer_cash'", "NULL")]
    [InlineData("'registration_revenue'", "'qr'")]
    public async Task OnlyTheOrganizersCash_HasAPaymentMethod(string type, string method)
    {
        var error = await FailsAsync(new Sample().Account(Guid.CreateVersion7(), type, method));

        Assert.Equal("ck_ledger_accounts_method", error.ConstraintName);
    }

    [Fact]
    public async Task NoTableStoresABalance()
    {
        await using var connection = await PostgresFixture.OpenAsync(database.AdminConnectionString);
        await using var command = new NpgsqlCommand(
            """
            SELECT count(*) FROM information_schema.columns c
            JOIN information_schema.tables t USING (table_schema, table_name)
            WHERE c.table_schema = 'payments' AND t.table_type = 'BASE TABLE' AND c.column_name LIKE '%balance%'
            """,
            connection);

        Assert.Equal(0L, await command.ExecuteScalarAsync());
    }

    private async Task<Sample> RecordPaymentAsync()
    {
        var payment = new Sample();
        await ExecuteAsync(
            database.AppConnectionString,
            payment.Accounts + payment.Transaction() + payment.Entry(payment.Cash, 120) + payment.Entry(payment.Revenue, -120));
        return payment;
    }

    private Task<PostgresException> FailsAsync(string sql) => FailsAsync(database.AppConnectionString, sql);

    private static Task<PostgresException> FailsAsync(string connectionString, string sql) =>
        Assert.ThrowsAsync<PostgresException>(() => ExecuteAsync(connectionString, sql));

    private static async Task ExecuteAsync(string connectionString, string sql)
    {
        await using var connection = await PostgresFixture.OpenAsync(connectionString);
        await using var transaction = await connection.BeginTransactionAsync();
        await using var command = new NpgsqlCommand(sql, connection, transaction);
        await command.ExecuteNonQueryAsync();
        await transaction.CommitAsync();
    }

    /// <summary>A payment of 120 BOB by QR, as SQL. The values are ids and constants, safe to inline.</summary>
    private sealed record Sample
    {
        public Guid Event { get; } = Guid.CreateVersion7();
        public Guid Registration { get; } = Guid.CreateVersion7();
        public Guid Submission { get; } = Guid.CreateVersion7();
        public Guid TransactionId { get; init; } = Guid.CreateVersion7();
        public Guid Cash { get; init; } = Guid.CreateVersion7();
        public Guid Revenue { get; init; } = Guid.CreateVersion7();

        public string Accounts =>
            Account(Cash, "'organizer_cash'", "'qr'") + Account(Revenue, "'registration_revenue'", "NULL");

        public string Account(Guid id, string type, string method) =>
            $"INSERT INTO payments.ledger_accounts VALUES ('{id}', '{Event}', {type}, {method}, 'BOB');\n";

        public string Transaction() =>
            $"""
            INSERT INTO payments.ledger_transactions
                (id, type, event_id, registration_id, payment_submission_id, actor_user_id, occurred_at, entry_count)
            VALUES ('{TransactionId}', 'payment_approved', '{Event}', '{Registration}', '{Submission}',
                '{Guid.CreateVersion7()}', now(), 2);

            """;

        public string Entry(
            Guid account,
            decimal amount,
            string currency = "BOB",
            Guid? registration = null,
            Guid? transaction = null) =>
            FormattableString.Invariant(
                $"""
                INSERT INTO payments.ledger_entries (id, transaction_id, account_id, registration_id, amount, currency)
                VALUES ('{Guid.CreateVersion7()}', '{transaction ?? TransactionId}', '{account}',
                    '{registration ?? Registration}', {amount}, '{currency}');

                """);

        public string Reversal(decimal amount = 120, string reason = "'Error'", Guid? id = null, Guid? original = null)
        {
            var reversalId = id ?? Guid.CreateVersion7();
            return $"""
                INSERT INTO payments.ledger_transactions
                    (id, type, event_id, registration_id, payment_submission_id, reversed_transaction_id, reason,
                     actor_user_id, occurred_at, entry_count)
                VALUES ('{reversalId}', 'reversal', '{Event}', '{Registration}', '{Submission}',
                    '{original ?? TransactionId}', {reason}, '{Guid.CreateVersion7()}', now(), 2);

                """
                + Entry(Cash, -amount, transaction: reversalId)
                + Entry(Revenue, amount, transaction: reversalId);
        }
    }
}
