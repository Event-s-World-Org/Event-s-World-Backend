using EventsWorld.Modules.Files.Application;
using EventsWorld.Modules.Files.Domain;
using Microsoft.EntityFrameworkCore;

namespace EventsWorld.Modules.Files.Infrastructure.Persistence;

internal sealed class FileStore(FilesDbContext dbContext) : IFileStore
{
    public async Task AddAsync(StoredFile file, CancellationToken cancellationToken = default)
    {
        await dbContext.StoredFiles.AddAsync(file, cancellationToken).ConfigureAwait(false);
    }

    public Task<StoredFile?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default) =>
        dbContext.StoredFiles.FirstOrDefaultAsync(f => f.Id == id, cancellationToken);

    public Task SaveChangesAsync(CancellationToken cancellationToken = default) =>
        dbContext.SaveChangesAsync(cancellationToken);
}
