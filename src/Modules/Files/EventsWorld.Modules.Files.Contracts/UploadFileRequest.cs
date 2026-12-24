namespace EventsWorld.Modules.Files.Contracts;

/// <summary>
/// Input for <see cref="IFilesModule.UploadAsync"/>.
/// The stream is read with a strict 5 MB limit and its real media type is validated by magic bytes;
/// <paramref name="DeclaredContentType"/> is never trusted.
/// </summary>
public sealed record UploadFileRequest(
    FilePurpose Purpose,
    Stream Content,
    string? DeclaredContentType = null,
    Guid? UploaderId = null);
