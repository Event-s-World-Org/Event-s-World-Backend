using EventsWorld.IntegrationTests.Infrastructure;
using EventsWorld.Modules.Files.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql;

namespace EventsWorld.IntegrationTests.Files;

/// <summary>Files stored before the purpose and uploader columns changed keep their meaning.</summary>
[Collection(DatabaseTestGroup.Name)]
public sealed class StoredFilesUpgradeTests(PostgresFixture database)
{
    [Fact]
    public async Task Migration_ConvertsTheExistingRows_AndCanBeUndone()
    {
        var name = $"files_upgrade_{Guid.CreateVersion7():N}";
        await ExecuteAsync(database.AdminConnectionString, $"CREATE DATABASE {name} OWNER ew_migrator");
        var connectionString = new NpgsqlConnectionStringBuilder(database.MigratorConnectionString)
        {
            Database = name,
            Pooling = false,
        }.ConnectionString;

        var options = new DbContextOptionsBuilder<FilesDbContext>()
            .UseNpgsql(connectionString, npgsql =>
                npgsql.MigrationsHistoryTable(HistoryRepository.DefaultTableName, FilesDbContext.Schema))
            .UseSnakeCaseNamingConvention()
            .Options;
        await using var context = new FilesDbContext(options);
        var migrator = context.GetService<IMigrator>();

        await migrator.MigrateAsync("AddStoredFiles");
        var uploader = Guid.CreateVersion7();
        foreach (var purpose in new[] { "EventCover", "PaymentQr", "PaymentVoucher", "RefundProof" })
        {
            await ExecuteAsync(
                connectionString,
                $"""
                INSERT INTO files.stored_files
                    (id, bucket, object_key, purpose, content_type, size_bytes, sha256, uploader_id, created_at)
                VALUES ('{Guid.CreateVersion7()}', 'b', '{purpose}', '{purpose}', 'image/png', 1, 'x', '{uploader}', now())
                """);
        }

        await migrator.MigrateAsync();

        var files = await context.StoredFiles.AsNoTracking().ToListAsync();
        Assert.Equal(4, files.Count);
        Assert.All(files, file =>
        {
            Assert.Equal(file.ObjectKey, file.Purpose.ToString());
            Assert.Equal(uploader, file.UploadedByUserId);
            Assert.Null(file.UploadedByRegistrationId);
        });

        await migrator.MigrateAsync("AddStoredFiles");
        await using var connection = await PostgresFixture.OpenAsync(connectionString);
        await using var command = new NpgsqlCommand(
            "SELECT count(*) FROM files.stored_files WHERE purpose = object_key", connection);
        Assert.Equal(4L, await command.ExecuteScalarAsync());
    }

    private static async Task ExecuteAsync(string connectionString, string sql)
    {
        await using var connection = await PostgresFixture.OpenAsync(connectionString);
        await using var command = new NpgsqlCommand(sql, connection);
        await command.ExecuteNonQueryAsync();
    }
}
