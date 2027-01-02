using EventsWorld.Shared.Kernel.Results;

namespace EventsWorld.Modules.Audit.Application;

internal static class AuditErrors
{
    public static readonly Error InvalidPage = Error.Validation(
        "audit.invalid_page",
        "Page must be greater than or equal to 1.");

    public static readonly Error InvalidPageSize = Error.Validation(
        "audit.invalid_page_size",
        $"Page size must be between 1 and {GetAuditLogsQuery.MaxPageSize}.");

    public static readonly Error InvalidDateRange = Error.Validation(
        "audit.invalid_date_range",
        "The 'from' timestamp cannot be later than the 'to' timestamp.");
}
