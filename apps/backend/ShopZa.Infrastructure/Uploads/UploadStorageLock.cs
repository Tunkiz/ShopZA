using Microsoft.EntityFrameworkCore;
using ShopZa.Infrastructure.Persistence;

namespace ShopZa.Infrastructure.Uploads;

internal static class UploadStorageLock
{
    public static Task<int> AcquireSharedAsync(ShopZaDbContext db, CancellationToken cancellationToken) =>
        db.Database.ExecuteSqlRawAsync("SELECT pg_advisory_xact_lock_shared(831749105)", cancellationToken);

    public static Task<int> AcquireExclusiveAsync(ShopZaDbContext db, CancellationToken cancellationToken) =>
        db.Database.ExecuteSqlRawAsync("SELECT pg_advisory_xact_lock(831749105)", cancellationToken);
}
