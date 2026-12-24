using EventsWorld.Modules.Files.Application;
using EventsWorld.Modules.Files.Domain;
using EventsWorld.Modules.Files.Infrastructure.Persistence;
using EventsWorld.Modules.Files.Infrastructure.Storage;
using EventsWorld.Shared.Infrastructure.Jobs;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace EventsWorld.Modules.Files.Infrastructure.Jobs;

/// <summary>
/// Daily scheduled job that deletes expired private objects from R2 (past <c>retain_until</c>,
/// e.g. 5 years for vouchers and refund proofs) and sets <c>deleted_at</c> while keeping metadata
/// and SHA-256 intact (TS-007, FR-08.4).
/// </summary>
internal sealed partial class FilesRetentionJob : ScheduledJob
{
    private const int BatchSize = 100;

    private readonly IServiceScopeFactory _scopeFactory;
    private readonly IOptions<R2Options> _options;
    private readonly ILogger<FilesRetentionJob> _logger;
    private readonly TimeProvider _timeProvider;

    public FilesRetentionJob(
        IServiceScopeFactory scopeFactory,
        IConfiguration configuration,
        IOptions<R2Options> options,
        ILogger<FilesRetentionJob> logger,
        TimeProvider? timeProvider = null)
        : base(configuration, logger, timeProvider)
    {
        _scopeFactory = scopeFactory ?? throw new ArgumentNullException(nameof(scopeFactory));
        _options = options ?? throw new ArgumentNullException(nameof(options));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
        _timeProvider = timeProvider ?? TimeProvider.System;
    }

    public override string JobName => "FilesRetention";

    public override TimeSpan Interval => TimeSpan.FromHours(24);

    protected override bool IsEnabled => _options.Value.RetentionJobEnabled;

    protected override async Task RunJobAsync(CancellationToken cancellationToken)
    {
        using var scope = _scopeFactory.CreateScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<FilesDbContext>();
        var fileStorage = scope.ServiceProvider.GetRequiredService<IFileStorage>();
        await PurgeExpiredFilesAsync(dbContext, fileStorage, cancellationToken).ConfigureAwait(false);
    }

    public async Task<int> PurgeExpiredFilesAsync(
        FilesDbContext dbContext,
        IFileStorage fileStorage,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(dbContext);
        ArgumentNullException.ThrowIfNull(fileStorage);

        var now = _timeProvider.GetUtcNow();
        var totalPurged = 0;

        while (true)
        {
            var expiredBatch = await dbContext.StoredFiles
                .Where(f => f.RetainUntil != null && f.RetainUntil <= now && f.DeletedAt == null)
                .OrderBy(f => f.RetainUntil)
                .Take(BatchSize)
                .ToListAsync(cancellationToken)
                .ConfigureAwait(false);

            if (expiredBatch.Count == 0)
            {
                break;
            }

            var batchPurged = 0;
            foreach (var file in expiredBatch)
            {
                if (!FilePurposePolicy.TryGet(file.Purpose, out var policy))
                {
                    LogUnknownPurpose(_logger, file.Id);
                    continue;
                }

                try
                {
                    await fileStorage
                        .DeleteAsync(policy.BucketKind, file.ObjectKey, cancellationToken)
                        .ConfigureAwait(false);

                    file.MarkDeleted(now);
                    batchPurged++;
                }
                catch (Exception ex) when (ex is not OperationCanceledException)
                {
                    LogDeleteFailed(_logger, ex, file.Id);
                }
            }

            if (batchPurged > 0)
            {
                await dbContext.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
                totalPurged += batchPurged;
            }

            if (expiredBatch.Count < BatchSize || batchPurged == 0)
            {
                break;
            }
        }

        if (totalPurged > 0)
        {
            LogPurged(_logger, totalPurged);
        }

        return totalPurged;
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Purged {PurgedCount} expired file(s) from storage while retaining metadata and SHA-256.")]
    private static partial void LogPurged(ILogger logger, int purgedCount);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Failed to delete expired storage object for file {FileId}; will retry on next run.")]
    private static partial void LogDeleteFailed(ILogger logger, Exception ex, Guid fileId);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Skipped expired file {FileId} because its purpose policy could not be resolved.")]
    private static partial void LogUnknownPurpose(ILogger logger, Guid fileId);
}
