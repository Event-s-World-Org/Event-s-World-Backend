using EventsWorld.Shared.Kernel.Results;

namespace EventsWorld.Modules.Files.Contracts;

/// <summary>
/// Public contract of the Files module (TS-007, NFR-01.3, NFR-04.3, FR-08.4).
/// Provides streamed upload with magic-byte validation, SHA-256 hashing, and public CDN or
/// 5-minute signed URLs without ever exposing storage keys.
/// </summary>
public interface IFilesModule
{
    /// <summary>
    /// Streams, validates (5 MB limit, magic bytes), hashes (SHA-256), uploads to R2 and records
    /// the metadata in <c>files.stored_files</c>.
    /// </summary>
    Task<Result<StoredFileDto>> UploadAsync(
        UploadFileRequest request,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Returns a 5-minute signed URL for private objects (to be served with
    /// <c>Cache-Control: private, no-store</c>) or the public CDN URL for event covers.
    /// It does not check who is asking: the caller must first authorize the user or participant
    /// for the event or registration the file belongs to.
    /// </summary>
    Task<Result<FileAccessUrl>> GetSignedUrlAsync(
        Guid fileId,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Returns the stored metadata and SHA-256 hash for a file, including soft-deleted records.
    /// </summary>
    Task<Result<StoredFileDto>> GetMetadataAsync(
        Guid fileId,
        CancellationToken cancellationToken = default);
}
