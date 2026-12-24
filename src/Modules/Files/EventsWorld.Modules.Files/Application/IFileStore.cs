using EventsWorld.Modules.Files.Domain;

namespace EventsWorld.Modules.Files.Application;

/// <summary>
/// Persistence port for <c>files.stored_files</c>, keeping Application independent of EF Core.
/// </summary>
internal interface IFileStore
{
    Task AddAsync(StoredFile file, CancellationToken cancellationToken = default);

    Task<StoredFile?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);

    Task SaveChangesAsync(CancellationToken cancellationToken = default);
}
