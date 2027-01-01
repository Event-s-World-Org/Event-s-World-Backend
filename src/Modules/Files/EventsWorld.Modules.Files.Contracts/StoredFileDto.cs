namespace EventsWorld.Modules.Files.Contracts;

/// <summary>
/// Public metadata for a stored file. Never exposes the storage bucket or R2 object key.
/// </summary>
public sealed record StoredFileDto(
    Guid Id,
    FilePurpose Purpose,
    string ContentType,
    long SizeBytes,
    string Sha256,
    Guid? UploadedByUserId,
    Guid? UploadedByRegistrationId,
    DateTimeOffset CreatedAt,
    DateTimeOffset? RetainUntil,
    DateTimeOffset? DeletedAt);
