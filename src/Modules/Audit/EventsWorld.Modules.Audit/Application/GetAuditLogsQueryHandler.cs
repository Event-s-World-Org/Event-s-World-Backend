using EventsWorld.Shared.Kernel.CQRS;
using EventsWorld.Shared.Kernel.Results;

namespace EventsWorld.Modules.Audit.Application;

/// <summary>Validates pagination and date bounds and executes <see cref="GetAuditLogsQuery"/>.</summary>
internal sealed class GetAuditLogsQueryHandler(IAuditLogStore store)
    : IQueryHandler<GetAuditLogsQuery, AuditLogPage>
{
    public async Task<Result<AuditLogPage>> HandleAsync(
        GetAuditLogsQuery query,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(query);

        if (query.Page < 1)
        {
            return Result.Failure<AuditLogPage>(AuditErrors.InvalidPage);
        }

        if (query.PageSize is < 1 or > GetAuditLogsQuery.MaxPageSize)
        {
            return Result.Failure<AuditLogPage>(AuditErrors.InvalidPageSize);
        }

        if (query.From is not null && query.To is not null && query.From > query.To)
        {
            return Result.Failure<AuditLogPage>(AuditErrors.InvalidDateRange);
        }

        var page = await store.QueryAsync(query, cancellationToken).ConfigureAwait(false);
        return Result.Success(page);
    }
}
