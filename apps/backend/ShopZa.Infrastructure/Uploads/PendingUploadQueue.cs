using Microsoft.EntityFrameworkCore;
using ShopZa.Infrastructure.Persistence;

namespace ShopZa.Infrastructure.Uploads;

public sealed class PendingUploadQueue(ShopZaDbContext db, QuarantineStorage storage)
{
    public const string Document = "VendorDocument";
    public const string Image = "ProductImage";
    private const int MaximumPendingPerAccount = 20;

    public async Task<PendingUpload> EnqueueAsync(
        Guid userId, Guid targetId, string kind, string fileName, string contentType, string? documentType,
        string? expectedReference, Stream content, CancellationToken cancellationToken)
    {
        if (kind is not (Document or Image))
            throw new ArgumentOutOfRangeException(nameof(kind));
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        await UploadStorageLock.AcquireSharedAsync(db, cancellationToken);
        await db.Database.ExecuteSqlInterpolatedAsync(
            $"SELECT 1 FROM identity.\"Users\" WHERE \"Id\" = {userId} FOR UPDATE", cancellationToken);
        if (await db.PendingUploads.CountAsync(upload => upload.UserId == userId &&
                upload.Status == UploadScanStatus.Pending, cancellationToken) >= MaximumPendingPerAccount)
            throw new UploadQueueFullException();
        if (kind == Document)
        {
            await db.Database.ExecuteSqlInterpolatedAsync(
                $"SELECT 1 FROM vendors.\"Vendors\" WHERE \"Id\" = {targetId} FOR UPDATE", cancellationToken);
            var vendor = await db.Vendors.AsNoTracking().SingleOrDefaultAsync(item => item.Id == targetId, cancellationToken);
            var existing = await db.VendorDocuments.AsNoTracking().SingleOrDefaultAsync(item =>
                item.VendorId == targetId && item.DocumentType == documentType, cancellationToken);
            if (vendor is null || !DocumentUploadState.CanUpload(vendor.Status, existing?.VerificationStatus, existing?.ScanStatus) ||
                !await db.VendorUsers.AnyAsync(item => item.VendorId == targetId && item.UserId == userId &&
                    item.Role == "Owner" && item.Status == "Active", cancellationToken) ||
                existing?.StorageReference != expectedReference)
                throw new UploadStateChangedException();
            if (await db.PendingUploads.AnyAsync(upload => upload.TargetId == targetId &&
                    upload.Kind == Document && upload.DocumentType == documentType &&
                    upload.Status == UploadScanStatus.Pending, cancellationToken))
                throw new UploadAlreadyPendingException();
            await db.PendingUploads.Where(upload => upload.TargetId == targetId && upload.Kind == Document &&
                    upload.DocumentType == documentType && upload.Status == UploadScanStatus.Failed)
                .ExecuteDeleteAsync(cancellationToken);
            if (vendor.Status == "Approved")
                await db.Vendors.Where(item => item.Id == targetId).ExecuteUpdateAsync(setters => setters
                    .SetProperty(item => item.VerificationStatus, "Pending")
                    .SetProperty(item => item.UpdatedAt, DateTimeOffset.UtcNow), cancellationToken);
        }
        if (kind == Image)
        {
            await db.Database.ExecuteSqlInterpolatedAsync(
                $"SELECT 1 FROM catalogue.\"Products\" WHERE \"Id\" = {targetId} FOR UPDATE", cancellationToken);
            var product = await db.Products.AsNoTracking().SingleOrDefaultAsync(item => item.Id == targetId, cancellationToken);
            if (product is null || product.Status is "Pending approval" or "Archived" or "Suspended" ||
                !await (from store in db.Stores
                    join vendor in db.Vendors on store.VendorId equals vendor.Id
                    join member in db.VendorUsers on vendor.Id equals member.VendorId
                    where store.Id == product.StoreId && vendor.Status == "Approved" &&
                          member.UserId == userId && member.Status == "Active"
                    select member.Id).AnyAsync(cancellationToken) ||
                (expectedReference is not null && !await db.ProductImages.AnyAsync(item =>
                    item.ProductId == targetId && item.StorageReference == expectedReference &&
                    item.ScanStatus == UploadScanStatus.Failed, cancellationToken)))
                throw new UploadStateChangedException();
            if (expectedReference is not null && await db.PendingUploads.AnyAsync(upload =>
                    upload.TargetId == targetId && upload.Kind == Image &&
                    upload.ExpectedReference == expectedReference && upload.Status == UploadScanStatus.Pending,
                    cancellationToken))
                throw new UploadAlreadyPendingException();
            var images = await db.ProductImages.CountAsync(image => image.ProductId == targetId, cancellationToken);
            var pendingNew = await db.PendingUploads.CountAsync(upload => upload.TargetId == targetId &&
                upload.Kind == Image && upload.ExpectedReference == null && upload.Status == UploadScanStatus.Pending,
                cancellationToken);
            if (expectedReference is null && images + pendingNew >= 6)
                throw new UploadQueueFullException();
            await db.PendingUploads.Where(upload => upload.TargetId == targetId && upload.Kind == Image &&
                    upload.ExpectedReference == expectedReference && upload.Status == UploadScanStatus.Failed)
                .ExecuteDeleteAsync(cancellationToken);
        }

        var reference = await storage.SaveAsync(content, cancellationToken);
        var committing = false;
        try
        {
            var upload = new PendingUpload
            {
                Id = Guid.NewGuid(), UserId = userId, TargetId = targetId, Kind = kind, FileName = fileName,
                ContentType = contentType, StorageReference = reference, DocumentType = documentType,
                ExpectedReference = expectedReference, Status = UploadScanStatus.Pending, CreatedAt = DateTimeOffset.UtcNow
            };
            db.PendingUploads.Add(upload);
            await db.SaveChangesAsync(cancellationToken);
            committing = true;
            await transaction.CommitAsync(cancellationToken);
            return upload;
        }
        catch
        {
            if (!committing) storage.Delete(reference);
            throw;
        }
    }

    public static async Task<MemoryStream> BufferAsync(Stream content, CancellationToken cancellationToken)
    {
        var result = new MemoryStream();
        try
        {
            var bytes = new byte[81920];
            int count;
            while ((count = await content.ReadAsync(bytes, cancellationToken)) > 0)
            {
                if (result.Length + count > 5 * 1024 * 1024)
                    throw new InvalidDataException("The upload exceeds 5 MB.");
                await result.WriteAsync(bytes.AsMemory(0, count), cancellationToken);
            }
            if (result.Length == 0) throw new InvalidDataException("The upload is empty.");
            result.Position = 0;
            return result;
        }
        catch
        {
            await result.DisposeAsync();
            throw;
        }
    }
}

public sealed class UploadQueueFullException() : Exception("The pending upload quota has been reached.");
public sealed class UploadAlreadyPendingException() : Exception("An upload is already awaiting a safety check.");
public sealed class UploadStateChangedException() : Exception("The upload target changed; reload and try again.");
