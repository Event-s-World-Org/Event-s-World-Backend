namespace EventsWorld.Modules.Files.Contracts;

/// <summary>
/// Resolved access URL for a stored file. Public files return a CDN URL with
/// <see cref="ExpiresAt"/> set to <c>null</c>; private files return a short-lived signed URL.
/// </summary>
public sealed record FileAccessUrl(
    string Url,
    bool IsPublic,
    DateTimeOffset? ExpiresAt);
