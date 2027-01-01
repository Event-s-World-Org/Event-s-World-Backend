using EventsWorld.Modules.Files.Contracts;
using EventsWorld.Shared.Kernel.Domain;
using EventsWorld.Shared.Kernel.Logging;

namespace EventsWorld.Modules.Files.Domain;

/// <summary>
/// Metadata record persisted in <c>files.stored_files</c> (database.md §3.5).
/// When an expired private object is removed from R2, <see cref="DeletedAt"/> is set while
/// preserving metadata and <see cref="Sha256"/> for auditability.
/// </summary>
internal sealed class StoredFile : Entity<Guid>
{
    private StoredFile() { }

    private StoredFile(
        Guid id,
        string bucket,
        string objectKey,
        FilePurpose purpose,
        string contentType,
        long sizeBytes,
        string sha256,
        Guid? uploadedByUserId,
        Guid? uploadedByRegistrationId,
        DateTimeOffset createdAt,
        DateTimeOffset? retainUntil)
        : base(id)
    {
        Bucket = bucket;
        ObjectKey = objectKey;
        Purpose = purpose;
        ContentType = contentType;
        SizeBytes = sizeBytes;
        Sha256 = sha256;
        UploadedByUserId = uploadedByUserId;
        UploadedByRegistrationId = uploadedByRegistrationId;
        CreatedAt = createdAt;
        RetainUntil = retainUntil;
    }

    public string Bucket { get; private set; } = string.Empty;

    [SensitiveData]
    public string ObjectKey { get; private set; } = string.Empty;

    public FilePurpose Purpose { get; private set; }

    public string ContentType { get; private set; } = string.Empty;

    public long SizeBytes { get; private set; }

    public string Sha256 { get; private set; } = string.Empty;

    public Guid? UploadedByUserId { get; private set; }

    /// <summary>Set when a participant uploads the file: participants have no user account.</summary>
    public Guid? UploadedByRegistrationId { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public DateTimeOffset? RetainUntil { get; private set; }

    public DateTimeOffset? DeletedAt { get; private set; }

    public bool IsDeleted => DeletedAt is not null;

    public static StoredFile Create(
        string bucket,
        string objectKey,
        FilePurpose purpose,
        string contentType,
        long sizeBytes,
        string sha256,
        Guid? uploadedByUserId,
        Guid? uploadedByRegistrationId,
        DateTimeOffset createdAt,
        DateTimeOffset? retainUntil)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(bucket);
        ArgumentException.ThrowIfNullOrWhiteSpace(objectKey);
        ArgumentException.ThrowIfNullOrWhiteSpace(contentType);
        ArgumentException.ThrowIfNullOrWhiteSpace(sha256);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(sizeBytes);

        if (uploadedByUserId is not null && uploadedByRegistrationId is not null)
        {
            throw new ArgumentException(
                "A file is uploaded by a user or by a participant, not both.", nameof(uploadedByRegistrationId));
        }

        return new StoredFile(
            Guid.CreateVersion7(),
            bucket,
            objectKey,
            purpose,
            contentType,
            sizeBytes,
            sha256,
            uploadedByUserId,
            uploadedByRegistrationId,
            createdAt,
            retainUntil);
    }

    public void MarkDeleted(DateTimeOffset deletedAt)
    {
        if (DeletedAt is null)
        {
            DeletedAt = deletedAt;
        }
    }

    public StoredFileDto ToDto() =>
        new(Id, Purpose, ContentType, SizeBytes, Sha256, UploadedByUserId, UploadedByRegistrationId, CreatedAt, RetainUntil, DeletedAt);
}
