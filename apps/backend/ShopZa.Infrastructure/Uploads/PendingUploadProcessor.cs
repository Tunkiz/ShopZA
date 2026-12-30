using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.EntityFrameworkCore.Storage;
using ShopZa.Infrastructure.Catalogue;
using ShopZa.Infrastructure.Persistence;
using ShopZa.Infrastructure.Vendors;

namespace ShopZa.Infrastructure.Uploads;

public sealed class PendingUploadProcessor(
    ShopZaDbContext db, QuarantineStorage quarantine, VendorDocumentStorage documents, ProductImageStorage images,
    ILogger<PendingUploadProcessor> logger)
{
    public async Task<bool> ProcessOneAsync(CancellationToken cancellationToken)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        await UploadStorageLock.AcquireSharedAsync(db, cancellationToken);
        var upload = await db.PendingUploads.FromSqlRaw("""
            SELECT * FROM platform."PendingUploads"
            WHERE "Status" = 'Pending'
            ORDER BY "CreatedAt"
            LIMIT 1 FOR UPDATE SKIP LOCKED
            """).SingleOrDefaultAsync(cancellationToken);
        if (upload is null) return false;
        if (upload.Kind == PendingUploadQueue.Image)
            return await ProcessImageAsync(upload, transaction, cancellationToken);
        if (upload.Kind != PendingUploadQueue.Document)
            throw new InvalidDataException($"Unknown pending upload kind: {upload.Kind}");

        await db.Database.ExecuteSqlInterpolatedAsync(
            $"SELECT 1 FROM vendors.\"Vendors\" WHERE \"Id\" = {upload.TargetId} FOR UPDATE", cancellationToken);
        var vendor = await db.Vendors.SingleOrDefaultAsync(item => item.Id == upload.TargetId, cancellationToken);
        var existing = await db.VendorDocuments.SingleOrDefaultAsync(item => item.VendorId == upload.TargetId &&
            item.DocumentType == upload.DocumentType, cancellationToken);
        var owner = await db.VendorUsers.AnyAsync(item => item.VendorId == upload.TargetId &&
            item.UserId == upload.UserId && item.Role == "Owner" && item.Status == "Active", cancellationToken);
        var allowed = owner && vendor is not null &&
            DocumentUploadState.CanUpload(vendor.Status, existing?.VerificationStatus, existing?.ScanStatus) &&
            existing?.StorageReference == upload.ExpectedReference &&
            upload.CreatedAt > DateTimeOffset.UtcNow.AddHours(-24);
        if (!allowed)
        {
            upload.Status = UploadScanStatus.Failed;
            await db.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            quarantine.Delete(upload.StorageReference);
            logger.LogWarning("Pending document {UploadId} expired or is no longer applicable.", upload.Id);
            return true;
        }

        VendorDocumentStorage.StoredVendorDocument stored;
        try
        {
            await using var input = quarantine.OpenRead(upload.StorageReference);
            stored = await documents.SaveAsync(input, upload.ContentType, cancellationToken);
        }
        catch (InvalidDataException exception)
        {
            upload.Status = UploadScanStatus.Failed;
            await db.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            quarantine.Delete(upload.StorageReference);
            logger.LogWarning(exception, "Pending document {UploadId} failed upload validation.", upload.Id);
            return true;
        }
        catch (Exception exception) when (exception is FileNotFoundException or DirectoryNotFoundException)
        {
            upload.Status = UploadScanStatus.Failed;
            await db.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            logger.LogError(exception, "Pending document {UploadId} is missing from quarantine.", upload.Id);
            return true;
        }

        var oldReference = existing?.StorageReference;
        var committing = false;
        try
        {
            if (existing is null)
            {
                existing = new VendorDocument
                {
                    Id = Guid.NewGuid(), VendorId = upload.TargetId, DocumentType = upload.DocumentType!,
                    StorageReference = stored.Reference, FileName = upload.FileName, ContentType = stored.ContentType,
                    SizeBytes = stored.SizeBytes, ScanStatus = UploadScanStatus.Clean,
                    VerificationStatus = "Pending", SubmittedAt = DateTimeOffset.UtcNow
                };
                db.VendorDocuments.Add(existing);
            }
            else
            {
                existing.StorageReference = stored.Reference;
                existing.FileName = upload.FileName;
                existing.ContentType = stored.ContentType;
                existing.SizeBytes = stored.SizeBytes;
                existing.ScanStatus = UploadScanStatus.Clean;
                existing.VerificationStatus = "Pending";
                existing.SubmittedAt = DateTimeOffset.UtcNow;
                existing.ReviewedBy = null;
                existing.ReviewedAt = null;
                existing.ReviewNote = null;
            }
            vendor!.UpdatedAt = DateTimeOffset.UtcNow;
            if (vendor.Status == "Approved") vendor.VerificationStatus = "Pending";
            db.PendingUploads.Remove(upload);
            await db.SaveChangesAsync(cancellationToken);
            committing = true;
            await transaction.CommitAsync(cancellationToken);
        }
        catch
        {
            if (!committing) await documents.DeleteAsync(stored.Reference);
            throw;
        }
        quarantine.Delete(upload.StorageReference);
        if (oldReference is not null) await documents.DeleteAsync(oldReference);
        return true;
    }

    private async Task<bool> ProcessImageAsync(
        PendingUpload upload, IDbContextTransaction transaction, CancellationToken cancellationToken)
    {
        await db.Database.ExecuteSqlInterpolatedAsync(
            $"SELECT 1 FROM catalogue.\"Products\" WHERE \"Id\" = {upload.TargetId} FOR UPDATE", cancellationToken);
        var product = await db.Products.SingleOrDefaultAsync(item => item.Id == upload.TargetId, cancellationToken);
        var allowed = product is not null && product.Status is not ("Archived" or "Suspended") &&
            await (from store in db.Stores
                join vendor in db.Vendors on store.VendorId equals vendor.Id
                join member in db.VendorUsers on vendor.Id equals member.VendorId
                where store.Id == product.StoreId && vendor.Status == "Approved" && member.UserId == upload.UserId &&
                      member.Status == "Active"
                select member.Id).AnyAsync(cancellationToken);
        var currentImages = await db.ProductImages.Where(item => item.ProductId == upload.TargetId)
            .OrderBy(item => item.DisplayOrder).ToListAsync(cancellationToken);
        var replaced = upload.ExpectedReference is null ? null : currentImages.SingleOrDefault(item =>
            item.StorageReference == upload.ExpectedReference && item.ScanStatus == UploadScanStatus.Failed);
        if (!allowed || upload.CreatedAt <= DateTimeOffset.UtcNow.AddHours(-24) ||
            (upload.ExpectedReference is null ? currentImages.Count >= 6 : replaced is null))
        {
            upload.Status = UploadScanStatus.Failed;
            await db.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            quarantine.Delete(upload.StorageReference);
            logger.LogWarning("Pending image {UploadId} expired or is no longer applicable.", upload.Id);
            return true;
        }

        (string Reference, long SizeBytes, string ContentType) stored;
        try
        {
            await using var input = quarantine.OpenRead(upload.StorageReference);
            stored = await images.SaveAsync(input, upload.ContentType, cancellationToken);
        }
        catch (InvalidDataException exception)
        {
            upload.Status = UploadScanStatus.Failed;
            await db.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            quarantine.Delete(upload.StorageReference);
            logger.LogWarning(exception, "Pending image {UploadId} failed upload validation.", upload.Id);
            return true;
        }
        catch (Exception exception) when (exception is FileNotFoundException or DirectoryNotFoundException)
        {
            upload.Status = UploadScanStatus.Failed;
            await db.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            logger.LogError(exception, "Pending image {UploadId} is missing from quarantine.", upload.Id);
            return true;
        }

        var committing = false;
        try
        {
            if (replaced is null)
            {
                db.ProductImages.Add(new ProductImage
                {
                    Id = Guid.NewGuid(), ProductId = upload.TargetId, StorageReference = stored.Reference,
                    ContentType = stored.ContentType, ScanStatus = UploadScanStatus.Clean,
                    DisplayOrder = currentImages.Count, IsPrimary = currentImages.Count == 0
                });
            }
            else
            {
                var changed = await db.ProductImages.Where(item => item.Id == replaced.Id &&
                        item.StorageReference == upload.ExpectedReference && item.ScanStatus == UploadScanStatus.Failed)
                    .ExecuteUpdateAsync(setters => setters
                        .SetProperty(item => item.StorageReference, stored.Reference)
                        .SetProperty(item => item.ContentType, stored.ContentType)
                        .SetProperty(item => item.ScanStatus, UploadScanStatus.Clean), cancellationToken);
                if (changed == 0)
                    throw new InvalidOperationException("The failed image changed during processing.");
            }
            if (product!.Status == "Approved")
            {
                product.Status = "Pending approval";
                product.ReviewReason = null;
                product.ReviewedBy = null;
                product.ReviewedAt = null;
            }
            product.UpdatedAt = DateTimeOffset.UtcNow;
            db.PendingUploads.Remove(upload);
            await db.SaveChangesAsync(cancellationToken);
            committing = true;
            await transaction.CommitAsync(cancellationToken);
        }
        catch
        {
            if (!committing) await images.DeleteAsync(stored.Reference);
            throw;
        }
        quarantine.Delete(upload.StorageReference);
        if (upload.ExpectedReference is not null) await images.DeleteAsync(upload.ExpectedReference);
        return true;
    }
}
