using EventsWorld.Shared.Kernel.Results;

namespace EventsWorld.Modules.Files.Domain;

internal static class FileErrors
{
    public static readonly Error EmptyFile = Error.Validation(
        "files.empty_file",
        "The uploaded file is empty.");

    public static readonly Error InvalidPurpose = Error.Validation(
        "files.invalid_purpose",
        "The specified file purpose is not supported.");

    public static readonly Error FileTooLarge = Error.PayloadTooLarge(
        "files.file_too_large",
        "The uploaded file exceeds the maximum allowed size of 5 MB.");

    public static readonly Error InvalidFileType = Error.UnsupportedMediaType(
        "files.invalid_file_type",
        "The file content does not match an allowed media type for this purpose.");

    public static readonly Error NotFound = Error.NotFound(
        "files.not_found",
        "The requested file was not found.");

    public static readonly Error Deleted = Error.NotFound(
        "files.deleted",
        "The requested file is no longer available because its retention period expired.");
}
