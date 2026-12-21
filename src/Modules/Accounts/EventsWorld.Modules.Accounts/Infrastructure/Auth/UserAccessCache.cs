using System.Collections.Concurrent;
using EventsWorld.Modules.Accounts.Contracts;
using EventsWorld.Modules.Accounts.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace EventsWorld.Modules.Accounts.Infrastructure.Auth;

/// <summary>Settings of the user access cache (<c>Auth</c> section).</summary>
internal sealed class UserAccessOptions
{
    public const string Section = "Auth";

    /// <summary>
    /// How long the global role and status are reused before reading <c>accounts.users</c> again.
    /// A suspension applies on every API instance within this time. 0 disables the cache.
    /// </summary>
    public int UserAccessCacheSeconds { get; set; } = 5;
}

/// <summary>
/// Reads the global role and status of a user, cached for a few seconds per API instance (ADR-0004).
/// Users without a profile are cached too, as null.
/// </summary>
internal sealed class UserAccessCache(
    IServiceScopeFactory scopeFactory,
    IOptions<UserAccessOptions> options,
    TimeProvider timeProvider)
{
    private const int PurgeThreshold = 10_000;

    private readonly ConcurrentDictionary<Guid, Entry> _entries = new();

    public async Task<UserAccess?> GetAsync(Guid userId, CancellationToken cancellationToken)
    {
        var now = timeProvider.GetUtcNow();
        if (_entries.TryGetValue(userId, out var cached) && cached.ExpiresAt > now)
        {
            return cached.Access;
        }

        var access = await LoadAsync(userId, cancellationToken).ConfigureAwait(false);

        var ttl = TimeSpan.FromSeconds(Math.Max(0, options.Value.UserAccessCacheSeconds));
        if (ttl > TimeSpan.Zero)
        {
            if (_entries.Count >= PurgeThreshold)
            {
                PurgeExpired(now);
            }

            _entries[userId] = new Entry(access, now + ttl);
        }

        return access;
    }

    /// <summary>Forgets a user's cached access, for example right after suspending them.</summary>
    public void Invalidate(Guid userId) => _entries.TryRemove(userId, out _);

    private async Task<UserAccess?> LoadAsync(Guid userId, CancellationToken cancellationToken)
    {
        using var scope = scopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AccountsDbContext>();

        return await db.Users
            .AsNoTracking()
            .Where(u => u.Id == userId)
            .Select(u => new UserAccess(u.GlobalRole, u.Status))
            .SingleOrDefaultAsync(cancellationToken)
            .ConfigureAwait(false);
    }

    private void PurgeExpired(DateTimeOffset now)
    {
        foreach (var (key, entry) in _entries)
        {
            if (entry.ExpiresAt <= now)
            {
                _entries.TryRemove(key, out _);
            }
        }
    }

    private sealed record Entry(UserAccess? Access, DateTimeOffset ExpiresAt);
}
