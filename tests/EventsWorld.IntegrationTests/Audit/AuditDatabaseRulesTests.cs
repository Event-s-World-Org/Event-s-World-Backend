using EventsWorld.IntegrationTests.Infrastructure;
using Npgsql;

namespace EventsWorld.IntegrationTests.Audit;

/// <summary>
/// Database-level invariants on <c>audit.audit_log</c> verified with plain SQL against PostgreSQL 17.
/// </summary>
[Collection(DatabaseTestGroup.Name)]
public sealed class AuditDatabaseRulesTests(PostgresFixture database)
{
    public static TheoryData<string> Changes =>
        new()
        {
            "UPDATE audit.audit_log SET reason = 'tampered'",
            "DELETE FROM audit.audit_log",
            "TRUNCATE audit.audit_log CASCADE",
        };

    [Theory]
    [MemberData(nameof(Changes))]
    public async Task AppRole_HasNoPermissionToChangeAuditLog(string sql)
    {
        await InsertSampleRowAsync();

        var error = await FailsAsync(database.AppConnectionString, sql);

        Assert.Equal(PostgresErrorCodes.InsufficientPrivilege, error.SqlState);
    }

    [Theory]
    [MemberData(nameof(Changes))]
    public async Task NotEvenTheOwner_CanChangeAuditLog(string sql)
    {
        await InsertSampleRowAsync();

        var error = await FailsAsync(database.MigratorConnectionString, sql);

        Assert.Equal(PostgresErrorCodes.RestrictViolation, error.SqlState);
    }

    private static readonly string[] ActorTypeConstraints = ["ck_audit_log_actor_type", "ck_audit_log_actor_identity"];

    [Fact]
    public async Task InvalidActorType_IsRejected()
    {
        var error = await FailsAsync(
            database.AppConnectionString,
            $"""
            INSERT INTO audit.audit_log (id, occurred_at, actor_type, action, entity_type)
            VALUES ('{Guid.CreateVersion7()}', now(), 'robot', 'EVENT_PUBLISHED', 'event')
            """);

        Assert.Equal(PostgresErrorCodes.CheckViolation, error.SqlState);
        Assert.Contains(error.ConstraintName, ActorTypeConstraints);
    }

    [Theory]
    [InlineData("user", "NULL", "NULL")]
    [InlineData("participant", "NULL", "NULL")]
    [InlineData("system", "'01900000-0000-7000-8000-000000000001'", "NULL")]
    [InlineData("user", "'01900000-0000-7000-8000-000000000001'", "'01900000-0000-7000-8000-000000000002'")]
    public async Task InconsistentActorIdentity_IsRejected(string actorType, string userIdSql, string registrationIdSql)
    {
        var error = await FailsAsync(
            database.AppConnectionString,
            $"""
            INSERT INTO audit.audit_log (id, occurred_at, actor_type, actor_user_id, actor_registration_id, action, entity_type)
            VALUES ('{Guid.CreateVersion7()}', now(), '{actorType}', {userIdSql}, {registrationIdSql}, 'EVENT_PUBLISHED', 'event')
            """);

        Assert.Equal("ck_audit_log_actor_identity", error.ConstraintName);
    }

    [Fact]
    public async Task BlankActionOrEntityType_IsRejected()
    {
        var actionError = await FailsAsync(
            database.AppConnectionString,
            $"""
            INSERT INTO audit.audit_log (id, occurred_at, actor_type, action, entity_type)
            VALUES ('{Guid.CreateVersion7()}', now(), 'system', '   ', 'event')
            """);
        Assert.Equal("ck_audit_log_action", actionError.ConstraintName);

        var entityError = await FailsAsync(
            database.AppConnectionString,
            $"""
            INSERT INTO audit.audit_log (id, occurred_at, actor_type, action, entity_type)
            VALUES ('{Guid.CreateVersion7()}', now(), 'system', 'EVENT_PUBLISHED', '   ')
            """);
        Assert.Equal("ck_audit_log_entity_type", entityError.ConstraintName);
    }

    [Fact]
    public async Task RequiredIndexes_ExistOnAuditLog()
    {
        await using var connection = new NpgsqlConnection(database.AdminConnectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(
            """
            SELECT indexname
            FROM pg_indexes
            WHERE schemaname = 'audit' AND tablename = 'audit_log'
            """,
            connection);

        var indexes = new List<string>();
        await using var reader = await command.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            indexes.Add(reader.GetString(0));
        }

        Assert.Contains("ix_audit_log_entity_type_entity_id", indexes);
        Assert.Contains("ix_audit_log_actor_user_id_occurred_at", indexes);
        Assert.Contains("ix_audit_log_action_occurred_at", indexes);
    }

    private async Task InsertSampleRowAsync()
    {
        await using var connection = new NpgsqlConnection(database.AppConnectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(
            """
            INSERT INTO audit.audit_log (id, occurred_at, actor_type, action, entity_type)
            VALUES (@id, now(), 'system', 'EVENT_PUBLISHED', 'event')
            """,
            connection);
        command.Parameters.AddWithValue("id", Guid.CreateVersion7());
        await command.ExecuteNonQueryAsync();
    }

    private static async Task<PostgresException> FailsAsync(string connectionString, string sql)
    {
        await using var connection = new NpgsqlConnection(connectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(sql, connection);

        return await Assert.ThrowsAsync<PostgresException>(() => command.ExecuteNonQueryAsync());
    }
}
