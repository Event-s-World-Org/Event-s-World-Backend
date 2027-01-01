using EventsWorld.Shared.Kernel.Logging;

namespace EventsWorld.Modules.Files.Contracts;

/// <summary>
/// Resolved access URL for a stored file. Public files return a CDN URL with
/// <see cref="ExpiresAt"/> set to <c>null</c>; private files return a short-lived signed URL.
/// Anyone who holds a signed URL can open the file until it expires, so logs never show it.
/// </summary>
public sealed record FileAccessUrl(
    [property: SensitiveData] string Url,
    bool IsPublic,
    DateTimeOffset? ExpiresAt);
