using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using ShopZa.Infrastructure.Catalogue;
using ShopZa.Infrastructure.Persistence;
using ShopZa.Infrastructure.Vendors;

namespace ShopZa.Infrastructure.Uploads;

public sealed class LegacyUploadMigration(
    ShopZaDbContext db,
    ProductImageStorage images,
    VendorDocumentStorage documents,
    ILogger<LegacyUploadMigration> logger)
{
    public async Task<int> RunAsync(CancellationToken cancellationToken)
    {
        await db.Database.OpenConnectionAsync(cancellationToken);
        var locked = false;
        try
        {
            await db.Database.ExecuteSqlRawAsync("SELECT pg_advisory_lock_shared(831749105)", cancellationToken);
            locked = true;
            return await RunLockedAsync(cancellationToken);
        }
        finally
        {
            try
            {
                if (locked)
                    await db.Database.ExecuteSqlRawAsync("SELECT pg_advisory_unlock_shared(831749105)", CancellationToken.None);
            }
            finally
            {
                await db.Database.CloseConnectionAsync();
            }
        }
    }

    private async Task<int> RunLockedAsync(CancellationToken cancellationToken)
    {
        var unresolved = 0;
        var pendingImages = await db.ProductImages.AsNoTracking()
            .Where(item => item.ScanStatus == UploadScanStatus.Pending)
            .Select(item => new { item.Id, item.StorageReference, item.ContentType })
            .ToListAsync(cancellationToken);
        foreach (var image in pendingImages)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var input = await images.OpenReadAsync(image.StorageReference);
            if (input is null)
            {
                logger.LogError("Pending product image {ImageId} is missing from configured storage.", image.Id);
                unresolved++;
                continue;
            }

            try
            {
                (string Reference, long SizeBytes, string ContentType) processed;
                await using (input)
                    processed = await images.SaveAsync(input, image.ContentType, cancellationToken);

                var changed = await db.ProductImages.Where(item => item.Id == image.Id &&
                        item.StorageReference == image.StorageReference &&
                        item.ScanStatus == UploadScanStatus.Pending)
                    .ExecuteUpdateAsync(setters => setters
                        .SetProperty(item => item.StorageReference, processed.Reference)
                        .SetProperty(item => item.ContentType, processed.ContentType)
                        .SetProperty(item => item.ScanStatus, UploadScanStatus.Clean), cancellationToken);
                if (changed == 1)
                    await images.DeleteAsync(image.StorageReference);
                else
                    await images.DeleteAsync(processed.Reference);
            }
            catch (InvalidDataException exception)
            {
                logger.LogWarning(exception, "Pending product image {ImageId} failed upload validation.", image.Id);
                var changed = await db.ProductImages.Where(item => item.Id == image.Id &&
                        item.StorageReference == image.StorageReference &&
                        item.ScanStatus == UploadScanStatus.Pending)
                    .ExecuteUpdateAsync(setters => setters
                        .SetProperty(item => item.ScanStatus, UploadScanStatus.Failed), cancellationToken);
                if (changed == 1)
                    await images.DeleteAsync(image.StorageReference);
            }
        }

        var pendingDocuments = await db.VendorDocuments.AsNoTracking()
            .Where(item => item.ScanStatus == UploadScanStatus.Pending)
            .Select(item => new { item.Id, item.StorageReference, item.ContentType })
            .ToListAsync(cancellationToken);
        foreach (var document in pendingDocuments)
        {
            cancellationToken.ThrowIfCancellationRequested();
            Stream input;
            try
            {
                input = await documents.OpenReadAsync(document.StorageReference);
            }
            catch (Exception exception) when (exception is FileNotFoundException or DirectoryNotFoundException)
            {
                logger.LogError("Pending vendor document {DocumentId} is missing from configured storage.", document.Id);
                unresolved++;
                continue;
            }

            try
            {
                VendorDocumentStorage.StoredVendorDocument processed;
                await using (input)
                    processed = await documents.SaveAsync(input, document.ContentType, cancellationToken);

                var changed = await db.VendorDocuments.Where(item => item.Id == document.Id &&
                        item.StorageReference == document.StorageReference &&
                        item.ScanStatus == UploadScanStatus.Pending)
                    .ExecuteUpdateAsync(setters => setters
                        .SetProperty(item => item.StorageReference, processed.Reference)
                        .SetProperty(item => item.ContentType, processed.ContentType)
                        .SetProperty(item => item.SizeBytes, processed.SizeBytes)
                        .SetProperty(item => item.ScanStatus, UploadScanStatus.Clean), cancellationToken);
                if (changed == 1)
                    await documents.DeleteAsync(document.StorageReference);
                else
                    await documents.DeleteAsync(processed.Reference);
            }
            catch (InvalidDataException exception)
            {
                logger.LogWarning(exception, "Pending vendor document {DocumentId} failed upload validation.", document.Id);
                var changed = await db.VendorDocuments.Where(item => item.Id == document.Id &&
                        item.StorageReference == document.StorageReference &&
                        item.ScanStatus == UploadScanStatus.Pending)
                    .ExecuteUpdateAsync(setters => setters
                        .SetProperty(item => item.ScanStatus, UploadScanStatus.Failed), cancellationToken);
                if (changed == 1)
                    await documents.DeleteAsync(document.StorageReference);
            }
        }

        var failedImages = await db.ProductImages.CountAsync(
            item => item.ScanStatus == UploadScanStatus.Failed, cancellationToken);
        var failedDocuments = await db.VendorDocuments.CountAsync(
            item => item.ScanStatus == UploadScanStatus.Failed, cancellationToken);
        return unresolved + failedImages + failedDocuments;
    }
}
