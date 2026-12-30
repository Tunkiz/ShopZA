using Microsoft.EntityFrameworkCore;
using ShopZa.Infrastructure.Persistence;

namespace ShopZa.Infrastructure.Uploads;

public sealed class PendingUploadCleanup(ShopZaDbContext db, QuarantineStorage storage, IFileStore files)
{
    public async Task RunAsync(CancellationToken cancellationToken)
    {
        var cutoff = DateTimeOffset.UtcNow.AddHours(-24);
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        await UploadStorageLock.AcquireExclusiveAsync(db, cancellationToken);
        var expired = await db.PendingUploads.FromSqlInterpolated($"""
            SELECT * FROM platform."PendingUploads"
            WHERE "Status" = 'Pending' AND "CreatedAt" <= {cutoff}
            ORDER BY "CreatedAt" LIMIT 200 FOR UPDATE SKIP LOCKED
            """).ToListAsync(cancellationToken);
        foreach (var upload in expired) upload.Status = UploadScanStatus.Failed;
        await db.SaveChangesAsync(cancellationToken);

        var failedReferences = db.PendingUploads.AsNoTracking()
            .Where(upload => upload.Status == UploadScanStatus.Failed)
            .Select(upload => upload.StorageReference).AsAsyncEnumerable();
        await foreach (var reference in failedReferences.WithCancellation(cancellationToken))
            storage.Delete(reference);
        await db.PendingUploads.Where(upload => upload.Status == UploadScanStatus.Failed &&
                upload.CreatedAt <= cutoff.AddHours(-24)).ExecuteDeleteAsync(cancellationToken);
        var deletions = await db.UploadFileDeletions.FromSqlRaw("""
            SELECT * FROM platform."UploadFileDeletions"
            ORDER BY "CreatedAt" LIMIT 200 FOR UPDATE SKIP LOCKED
            """).ToListAsync(cancellationToken);
        foreach (var deletion in deletions)
        {
            var area = deletion.Area switch
            {
                nameof(UploadStorageArea.ProductImages) => UploadStorageArea.ProductImages,
                nameof(UploadStorageArea.VendorDocuments) => UploadStorageArea.VendorDocuments,
                nameof(UploadStorageArea.Quarantine) => UploadStorageArea.Quarantine,
                _ => throw new InvalidDataException("Unknown upload deletion area.")
            };
            var stillUsed = area switch
            {
                UploadStorageArea.ProductImages => await db.ProductImages.AnyAsync(
                    item => item.StorageReference == deletion.StorageReference, cancellationToken),
                UploadStorageArea.VendorDocuments => await db.VendorDocuments.AnyAsync(
                    item => item.StorageReference == deletion.StorageReference, cancellationToken),
                UploadStorageArea.Quarantine => await db.PendingUploads.AnyAsync(
                    item => item.StorageReference == deletion.StorageReference, cancellationToken),
                _ => throw new InvalidDataException("Unknown upload deletion area.")
            };
            if (!stillUsed) files.Delete(area, deletion.StorageReference);
            db.UploadFileDeletions.Remove(deletion);
        }
        await db.SaveChangesAsync(cancellationToken);
        var removedOrphans = 0;
        foreach (var reference in storage.FindOlderThan(cutoff))
        {
            if (!await db.PendingUploads.AnyAsync(upload => upload.StorageReference == reference, cancellationToken))
            {
                storage.Delete(reference);
                if (++removedOrphans == 200) break;
            }
        }
        await DeleteOrphansAsync(UploadStorageArea.ProductImages, cutoff, cancellationToken);
        await DeleteOrphansAsync(UploadStorageArea.VendorDocuments, cutoff, cancellationToken);
        await transaction.CommitAsync(cancellationToken);
    }

    private async Task DeleteOrphansAsync(
        UploadStorageArea area, DateTimeOffset cutoff, CancellationToken cancellationToken)
    {
        var batch = new List<string>(200);
        var removed = 0;
        foreach (var reference in files.FindOlderThan(area, cutoff))
        {
            batch.Add(reference);
            if (batch.Count < 200) continue;
            removed += await DeleteBatchAsync(area, batch, cancellationToken);
            batch.Clear();
            if (removed >= 200) return;
        }
        if (batch.Count > 0) await DeleteBatchAsync(area, batch, cancellationToken);
    }

    private async Task<int> DeleteBatchAsync(
        UploadStorageArea area, List<string> references, CancellationToken cancellationToken)
    {
        var used = area == UploadStorageArea.ProductImages
            ? await db.ProductImages.AsNoTracking().Where(item => references.Contains(item.StorageReference))
                .Select(item => item.StorageReference).ToListAsync(cancellationToken)
            : await db.VendorDocuments.AsNoTracking().Where(item => references.Contains(item.StorageReference))
                .Select(item => item.StorageReference).ToListAsync(cancellationToken);
        var usedReferences = used.ToHashSet(StringComparer.Ordinal);
        var removed = 0;
        foreach (var reference in references)
        {
            if (usedReferences.Contains(reference)) continue;
            files.Delete(area, reference);
            removed++;
        }
        return removed;
    }
}
