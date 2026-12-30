using System.Text;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using ShopZa.Application.Identity;
using ShopZa.Application.Vendors;
using ShopZa.Contracts.Vendors;
using ShopZa.Infrastructure.Persistence;
using ShopZa.Infrastructure.Uploads;
using ShopZa.Infrastructure.Vendors;

namespace ShopZa.Infrastructure.Vendors;

public sealed class VendorOnboardingService(
    ShopZaDbContext db,
    IVendorOnboardingIdentity identity,
    VendorDocumentStorage documentStorage,
    PendingUploadQueue uploadQueue,
    VendorOnboardingPolicy policy) : IVendorOnboardingService
{
    private const string Draft = "Draft";
    private const string Submitted = "Submitted";
    private const string Approved = "Approved";
    private const string Rejected = "Rejected";
    private static readonly string[] RequiredDocumentTypes =
        ["BusinessRegistration", "BankConfirmation", "AuthorizedPersonId"];

    public async Task<VendorApplicationResponse?> GetMyApplicationAsync(
        Guid userId, CancellationToken cancellationToken)
    {
        var vendor = await GetOwnedVendorAsync(userId, cancellationToken);
        return vendor is null ? null : await ApplicationResponseAsync(vendor, cancellationToken);
    }

    public async Task<VendorApplicationResponse?> SaveDraftAsync(
        Guid userId, VendorApplicationDraftRequest request, CancellationToken cancellationToken)
    {
        var user = await identity.GetUserAsync(userId);
        if (user is null || (!user.Value.IsVendorApplicant && !user.Value.IsVendor))
            return null;

        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        var now = DateTimeOffset.UtcNow;
        var vendor = await GetOwnedVendorAsync(userId, cancellationToken);
        if (vendor is null)
        {
            if (!user.Value.IsVendorApplicant) return null;
            vendor = new Vendor
            {
                Id = Guid.NewGuid(),
                BusinessName = string.Empty,
                TradingName = string.Empty,
                RegistrationNumber = string.Empty,
                BusinessType = string.Empty,
                ContactPerson = string.Empty,
                Email = user.Value.Email,
                PhoneNumber = string.Empty,
                City = string.Empty,
                Province = string.Empty,
                Status = Draft,
                VerificationStatus = "Pending",
                AgreementVersion = string.Empty,
                CreatedAt = now,
                UpdatedAt = now
            };
            db.Vendors.Add(vendor);
            db.VendorUsers.Add(new VendorUser
            {
                Id = Guid.NewGuid(),
                VendorId = vendor.Id,
                UserId = userId,
                Role = "Owner",
                Status = "Active"
            });
        }
        else
        {
            await db.Database.ExecuteSqlInterpolatedAsync(
                $"SELECT 1 FROM vendors.\"Vendors\" WHERE \"Id\" = {vendor.Id} FOR UPDATE", cancellationToken);
            await db.Entry(vendor).ReloadAsync(cancellationToken);
            if (db.Entry(vendor).State == EntityState.Detached || vendor.Status is not (Draft or Rejected) ||
                !await db.VendorUsers.AnyAsync(item => item.VendorId == vendor.Id && item.UserId == userId &&
                    item.Role == "Owner" && item.Status == "Active", cancellationToken))
                return null;
        }

        vendor.BusinessName = Clean(request.BusinessName);
        vendor.TradingName = Clean(request.TradingName);
        vendor.RegistrationNumber = Clean(request.RegistrationNumber);
        vendor.VatNumber = CleanNullable(request.VatNumber);
        vendor.BusinessType = Clean(request.BusinessType);
        vendor.ContactPerson = Clean(request.ContactPerson);
        vendor.Email = Clean(request.Email);
        vendor.PhoneNumber = Clean(request.PhoneNumber);
        vendor.BusinessAddress = CleanNullable(request.BusinessAddress);
        vendor.City = Clean(request.City);
        vendor.Province = Clean(request.Province);
        vendor.Status = Draft;
        vendor.VerificationStatus = "Pending";
        vendor.ReviewReason = null;
        vendor.UpdatedAt = now;
        if (request.FirstStore?.ServiceAreas is { Count: > 0 } draftAreas && !ValidAreas(draftAreas))
            return null;
        if (request.FirstStore is not null)
            await SaveFirstStoreDraftAsync(vendor, request.FirstStore, now, cancellationToken);
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return await ApplicationResponseAsync(vendor, cancellationToken);
    }

    public async Task<VendorReviewResult> SubmitAsync(
        Guid userId, string agreementVersion, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(policy.AgreementVersion))
            return VendorReviewResult.AgreementUnavailable;
        if (!string.Equals(agreementVersion, policy.AgreementVersion, StringComparison.Ordinal))
            return VendorReviewResult.InvalidAgreement;
        var vendor = await GetOwnedVendorAsync(userId, cancellationToken);
        if (vendor is null) return VendorReviewResult.NotFound;
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        await db.Database.ExecuteSqlInterpolatedAsync(
            $"SELECT 1 FROM vendors.\"Vendors\" WHERE \"Id\" = {vendor.Id} FOR UPDATE", cancellationToken);
        await db.Entry(vendor).ReloadAsync(cancellationToken);
        if (db.Entry(vendor).State == EntityState.Detached ||
            !await db.VendorUsers.AnyAsync(item => item.VendorId == vendor.Id && item.UserId == userId &&
                item.Role == "Owner" && item.Status == "Active", cancellationToken))
            return VendorReviewResult.NotFound;
        if (vendor.Status is not (Draft or Rejected)) return VendorReviewResult.InvalidState;
        if (string.IsNullOrWhiteSpace(vendor.BusinessName) ||
            string.IsNullOrWhiteSpace(vendor.TradingName) ||
            string.IsNullOrWhiteSpace(vendor.RegistrationNumber) ||
            string.IsNullOrWhiteSpace(vendor.BusinessType) ||
            string.IsNullOrWhiteSpace(vendor.ContactPerson) ||
            string.IsNullOrWhiteSpace(vendor.Email) ||
            string.IsNullOrWhiteSpace(vendor.PhoneNumber) ||
            string.IsNullOrWhiteSpace(vendor.City) ||
            string.IsNullOrWhiteSpace(vendor.Province))
            return VendorReviewResult.InvalidState;

        var store = await db.Stores.AnyAsync(item => item.VendorId == vendor.Id &&
            !string.IsNullOrWhiteSpace(item.Name) && !string.IsNullOrWhiteSpace(item.Address) &&
            !string.IsNullOrWhiteSpace(item.City) && !string.IsNullOrWhiteSpace(item.PhoneNumber) &&
            !string.IsNullOrWhiteSpace(item.MainCategory), cancellationToken);
        if (!store) return VendorReviewResult.InvalidState;
        var documents = await db.VendorDocuments.Where(document =>
                document.VendorId == vendor.Id && document.ScanStatus == UploadScanStatus.Clean)
            .ToListAsync(cancellationToken);
        if (await db.PendingUploads.AnyAsync(upload => upload.TargetId == vendor.Id &&
                upload.Kind == PendingUploadQueue.Document && upload.Status == UploadScanStatus.Pending, cancellationToken))
            return VendorReviewResult.DocumentsIncomplete;
        if (RequiredDocumentTypes.Any(type => documents.All(document =>
                document.DocumentType != type || document.VerificationStatus == Rejected)) ||
            (!string.IsNullOrWhiteSpace(vendor.VatNumber) &&
             documents.All(document => document.DocumentType != "VatCertificate" ||
                 document.VerificationStatus == Rejected)))
            return VendorReviewResult.DocumentsIncomplete;
        var firstStoreId = await db.Stores.Where(item => item.VendorId == vendor.Id)
            .Select(item => (Guid?)item.Id).FirstOrDefaultAsync(cancellationToken);
        if (firstStoreId is null || !await db.StoreServiceAreas.AnyAsync(area =>
                area.StoreId == firstStoreId && area.IsActive, cancellationToken))
            return VendorReviewResult.InvalidState;

        var now = DateTimeOffset.UtcNow;
        vendor.Status = Submitted;
        vendor.VerificationStatus = "Pending";
        vendor.AgreementVersion = agreementVersion;
        vendor.AgreementAcceptedAt = now;
        vendor.SubmittedAt = now;
        vendor.ReviewReason = null;
        vendor.UpdatedAt = now;
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return VendorReviewResult.Success;
    }

    public async Task<VendorDocumentSummary?> UploadDocumentAsync(
        Guid userId, string documentType, string fileName, string contentType, long sizeBytes, Stream content,
        CancellationToken cancellationToken)
    {
        if (!IsDocumentType(documentType) || sizeBytes is <= 0 or > 5 * 1024 * 1024)
            return null;
        var vendor = await GetOwnedVendorAsync(userId, cancellationToken);
        if (vendor is null) return null;
        var safeFileName = Path.GetFileName(fileName);
        if (string.IsNullOrWhiteSpace(safeFileName) || safeFileName.Length > 255 ||
            safeFileName.Any(char.IsControl))
            return null;

        var existing = await db.VendorDocuments.SingleOrDefaultAsync(document =>
            document.VendorId == vendor.Id && document.DocumentType == documentType, cancellationToken);
        if (!DocumentUploadState.CanUpload(vendor.Status, existing?.VerificationStatus, existing?.ScanStatus))
            return null;
        await using var buffer = await PendingUploadQueue.BufferAsync(content, cancellationToken);
        ProcessedUpload prepared;
        try
        {
            prepared = await documentStorage.PrepareAsync(buffer, cancellationToken);
        }
        catch (UploadScannerUnavailableException)
        {
            buffer.Position = 0;
            var pending = await uploadQueue.EnqueueAsync(userId, vendor.Id, PendingUploadQueue.Document, safeFileName,
                contentType, documentType, existing?.StorageReference, buffer, cancellationToken);
            return new VendorDocumentSummary(pending.Id, documentType, safeFileName, "Pending",
                pending.CreatedAt, null, UploadScanStatus.Pending);
        }
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        var committing = false;
        VendorDocumentStorage.StoredVendorDocument? stored = null;
        string? oldReference = null;
        try
        {
        await UploadStorageLock.AcquireSharedAsync(db, cancellationToken);
        stored = await documentStorage.StoreAsync(prepared, cancellationToken);
        await db.Database.ExecuteSqlInterpolatedAsync(
            $"SELECT 1 FROM vendors.\"Vendors\" WHERE \"Id\" = {vendor.Id} FOR UPDATE", cancellationToken);
        await db.Entry(vendor).ReloadAsync(cancellationToken);
        var stillOwned = await db.VendorUsers.AnyAsync(member => member.VendorId == vendor.Id &&
            member.UserId == userId && member.Role == "Owner" && member.Status == "Active", cancellationToken);
        if (existing is not null) db.Entry(existing).State = EntityState.Detached;
        existing = await db.VendorDocuments.SingleOrDefaultAsync(document =>
            document.VendorId == vendor.Id && document.DocumentType == documentType, cancellationToken);
        if (!stillOwned || db.Entry(vendor).State == EntityState.Detached ||
            !DocumentUploadState.CanUpload(vendor.Status, existing?.VerificationStatus, existing?.ScanStatus))
        {
            await transaction.RollbackAsync(cancellationToken);
            await documentStorage.DeleteAsync(stored.Reference);
            return null;
        }
        if (await db.PendingUploads.AnyAsync(upload => upload.TargetId == vendor.Id &&
                upload.Kind == PendingUploadQueue.Document && upload.DocumentType == documentType &&
                upload.Status == UploadScanStatus.Pending, cancellationToken))
            throw new UploadAlreadyPendingException();
        oldReference = existing?.StorageReference;
        await db.PendingUploads.Where(upload => upload.TargetId == vendor.Id &&
                upload.Kind == PendingUploadQueue.Document && upload.DocumentType == documentType &&
                upload.Status == UploadScanStatus.Failed).ExecuteDeleteAsync(cancellationToken);
        var now = DateTimeOffset.UtcNow;
        if (existing is null)
        {
            existing = new VendorDocument
            {
                Id = Guid.NewGuid(),
                VendorId = vendor.Id,
                DocumentType = documentType,
                StorageReference = stored.Reference,
                FileName = safeFileName,
                ContentType = stored.ContentType,
                ScanStatus = UploadScanStatus.Clean,
                SizeBytes = stored.SizeBytes,
                VerificationStatus = "Pending",
                SubmittedAt = now
            };
            db.VendorDocuments.Add(existing);
        }
        else
        {
            existing.StorageReference = stored.Reference;
            existing.FileName = safeFileName;
            existing.ContentType = stored.ContentType;
            existing.ScanStatus = UploadScanStatus.Clean;
            existing.SizeBytes = stored.SizeBytes;
            existing.VerificationStatus = "Pending";
            existing.SubmittedAt = now;
            existing.ReviewedBy = null;
            existing.ReviewedAt = null;
            existing.ReviewNote = null;
        }

        vendor.UpdatedAt = now;
        if (vendor.Status == Approved) vendor.VerificationStatus = "Pending";
        await db.SaveChangesAsync(cancellationToken);
        committing = true;
        await transaction.CommitAsync(cancellationToken);
        }
        catch
        {
            if (!committing && stored is not null) await documentStorage.DeleteAsync(stored.Reference);
            throw;
        }
        if (oldReference is not null)
            await documentStorage.DeleteAsync(oldReference);
        return ToSummary(existing);
    }

    public async Task<VendorDocumentFile?> OpenDocumentAsync(
        Guid? ownerUserId, Guid? vendorId, Guid documentId, CancellationToken cancellationToken)
    {
        var document = await db.VendorDocuments.AsNoTracking().SingleOrDefaultAsync(item =>
            item.Id == documentId && item.ScanStatus == UploadScanStatus.Clean &&
            (vendorId == null || item.VendorId == vendorId), cancellationToken);
        if (document is null) return null;
        if (ownerUserId is not null)
        {
            var ownedVendorId = await db.VendorUsers.Where(member =>
                member.UserId == ownerUserId && member.Status == "Active" && member.Role == "Owner")
                .Select(member => (Guid?)member.VendorId).SingleOrDefaultAsync(cancellationToken);
            if (ownedVendorId != document.VendorId) return null;
        }
        var content = await documentStorage.OpenReadAsync(document.StorageReference);
        return new VendorDocumentFile(content, document.ContentType, document.FileName);
    }

    public async Task<IReadOnlyList<VendorStoreResponse>> GetMyStoresAsync(
        Guid userId, CancellationToken cancellationToken)
    {
        var vendor = await GetOwnedVendorAsync(userId, cancellationToken);
        if (vendor is null) return [];
        return await StoreResponsesAsync(db.Stores.Where(store => store.VendorId == vendor.Id), cancellationToken);
    }

    public async Task<VendorStoreResponse?> CreateStoreAsync(
        Guid userId, VendorStoreRequest request, CancellationToken cancellationToken)
    {
        var vendor = await GetOwnedVendorAsync(userId, cancellationToken);
        if (vendor is null || vendor.Status != Approved || !ValidAreas(request.ServiceAreas) ||
            !ValidOperatingHours(request.OperatingHours))
            return null;
        var now = DateTimeOffset.UtcNow;
        var store = new Store
        {
            Id = Guid.NewGuid(),
            VendorId = vendor.Id,
            Name = request.Name.Trim(),
            Slug = CreateSlug(request.Name),
            Address = request.Address.Trim(),
            City = request.City.Trim(),
            Province = request.Province.Trim(),
            PostalCode = CleanNullable(request.PostalCode),
            PhoneNumber = request.PhoneNumber.Trim(),
            MainCategory = request.MainCategory.Trim(),
            CollectionEnabled = request.CollectionEnabled,
            OperatingHours = JsonSerializer.Serialize(request.OperatingHours),
            Status = "Pending",
            CreatedAt = now,
            UpdatedAt = now
        };
        db.Stores.Add(store);
        AddServiceAreas(store, request.ServiceAreas);
        await db.SaveChangesAsync(cancellationToken);
        return await StoreResponseAsync(store, cancellationToken);
    }

    public async Task<VendorStoreResponse?> UpdateStoreAsync(
        Guid userId, Guid storeId, VendorStoreRequest request, CancellationToken cancellationToken)
    {
        var vendor = await GetOwnedVendorAsync(userId, cancellationToken);
        if (vendor is null || vendor.Status != Approved || !ValidAreas(request.ServiceAreas) ||
            !ValidOperatingHours(request.OperatingHours))
            return null;
        var store = await db.Stores.SingleOrDefaultAsync(item =>
            item.Id == storeId && item.VendorId == vendor.Id, cancellationToken);
        if (store is null) return null;
        store.Name = request.Name.Trim();
        store.Slug = CreateSlug(request.Name);
        store.Address = request.Address.Trim();
        store.City = request.City.Trim();
        store.Province = request.Province.Trim();
        store.PostalCode = CleanNullable(request.PostalCode);
        store.PhoneNumber = request.PhoneNumber.Trim();
        store.MainCategory = request.MainCategory.Trim();
        store.CollectionEnabled = request.CollectionEnabled;
        store.OperatingHours = JsonSerializer.Serialize(request.OperatingHours);
        store.Status = "Pending";
        store.ReviewReason = null;
        store.ReviewedBy = null;
        store.ReviewedAt = null;
        store.UpdatedAt = DateTimeOffset.UtcNow;
        var areas = await db.StoreServiceAreas.Where(area => area.StoreId == store.Id)
            .ToListAsync(cancellationToken);
        db.StoreServiceAreas.RemoveRange(areas);
        AddServiceAreas(store, request.ServiceAreas);
        await db.SaveChangesAsync(cancellationToken);
        return await StoreResponseAsync(store, cancellationToken);
    }

    public async Task<IReadOnlyList<AdminVendorSummary>> ListVendorsAsync(
        string? status, CancellationToken cancellationToken)
    {
        var query = db.Vendors.AsNoTracking();
        if (!string.IsNullOrWhiteSpace(status)) query = query.Where(vendor => vendor.Status == status);
        return await query.OrderByDescending(vendor => vendor.CreatedAt).Take(200)
            .Select(vendor => new AdminVendorSummary(vendor.Id, vendor.BusinessName, vendor.TradingName,
                vendor.ContactPerson, vendor.Email, vendor.Status, vendor.VerificationStatus,
                vendor.CreatedAt, vendor.SubmittedAt))
            .ToListAsync(cancellationToken);
    }

    public async Task<AdminVendorDetail?> GetVendorAsync(
        Guid vendorId, CancellationToken cancellationToken)
    {
        var vendor = await db.Vendors.AsNoTracking().SingleOrDefaultAsync(item => item.Id == vendorId, cancellationToken);
        if (vendor is null) return null;
        var documents = await DocumentSummariesAsync(vendorId, cancellationToken);
        var stores = await StoreResponsesAsync(db.Stores.AsNoTracking().Where(store => store.VendorId == vendorId),
            cancellationToken);
        return new AdminVendorDetail(vendor.Id, vendor.BusinessName, vendor.TradingName, vendor.RegistrationNumber,
            vendor.VatNumber, vendor.BusinessType, vendor.ContactPerson, vendor.Email, vendor.PhoneNumber,
            vendor.BusinessAddress, vendor.City, vendor.Province, vendor.Status, vendor.VerificationStatus,
            vendor.AgreementVersion, vendor.AgreementAcceptedAt, vendor.SubmittedAt, vendor.ReviewedAt,
            vendor.ReviewReason, documents, stores);
    }

    public async Task<VendorReviewResult> ReviewDocumentAsync(
        Guid actorId, Guid vendorId, Guid documentId, bool verified, string? note,
        CancellationToken cancellationToken)
    {
        if (!verified && (string.IsNullOrWhiteSpace(note) || note.Trim().Length < 10))
            return VendorReviewResult.InvalidReason;
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        await db.Database.ExecuteSqlInterpolatedAsync(
            $"SELECT 1 FROM vendors.\"Vendors\" WHERE \"Id\" = {vendorId} FOR UPDATE", cancellationToken);
        var vendor = await db.Vendors.SingleOrDefaultAsync(item => item.Id == vendorId, cancellationToken);
        var document = await db.VendorDocuments.SingleOrDefaultAsync(item =>
            item.Id == documentId && item.VendorId == vendorId, cancellationToken);
        if (vendor is null || document is null) return VendorReviewResult.NotFound;
        await db.Entry(vendor).ReloadAsync(cancellationToken);
        await db.Entry(document).ReloadAsync(cancellationToken);
        if (db.Entry(vendor).State == EntityState.Detached || db.Entry(document).State == EntityState.Detached)
            return VendorReviewResult.NotFound;
        if (document.ScanStatus != UploadScanStatus.Clean) return VendorReviewResult.InvalidState;
        if (await db.PendingUploads.AnyAsync(upload => upload.TargetId == vendorId &&
                upload.Kind == PendingUploadQueue.Document && upload.DocumentType == document.DocumentType &&
                upload.Status == UploadScanStatus.Pending, cancellationToken))
            return VendorReviewResult.InvalidState;
        if (vendor.Status is not (Submitted or "UnderReview" or Approved)) return VendorReviewResult.InvalidState;
        if (vendor.Status == Approved && document.VerificationStatus == "Verified")
            return VendorReviewResult.InvalidState;
        document.VerificationStatus = verified ? "Verified" : Rejected;
        document.ReviewedBy = actorId;
        document.ReviewedAt = DateTimeOffset.UtcNow;
        document.ReviewNote = CleanNullable(note);
        await db.SaveChangesAsync(cancellationToken);
        if (vendor.Status == Approved)
        {
            var documents = await db.VendorDocuments.AsNoTracking().Where(item => item.VendorId == vendorId)
                .ToListAsync(cancellationToken);
            var requiredTypes = string.IsNullOrWhiteSpace(vendor.VatNumber)
                ? RequiredDocumentTypes : [.. RequiredDocumentTypes, "VatCertificate"];
            var required = documents.Where(item => requiredTypes.Contains(item.DocumentType)).ToList();
            var allVerified = requiredTypes.All(type => required.Any(item => item.DocumentType == type &&
                item.ScanStatus == UploadScanStatus.Clean && item.VerificationStatus == "Verified"));
            var anyRejected = required.Any(item => item.VerificationStatus == Rejected);
            var hasPending = await db.PendingUploads.AnyAsync(item => item.TargetId == vendorId &&
                item.Kind == PendingUploadQueue.Document && item.Status == UploadScanStatus.Pending, cancellationToken);
            vendor.VerificationStatus = allVerified && !hasPending ? "Verified" : anyRejected ? Rejected : "Pending";
            vendor.UpdatedAt = DateTimeOffset.UtcNow;
            await db.SaveChangesAsync(cancellationToken);
        }
        await transaction.CommitAsync(cancellationToken);
        return VendorReviewResult.Success;
    }

    public async Task<VendorReviewResult> ReviewVendorAsync(
        Guid actorId, Guid vendorId, bool approved, string? reason,
        CancellationToken cancellationToken)
    {
        if (!approved && (string.IsNullOrWhiteSpace(reason) || reason.Trim().Length < 10))
            return VendorReviewResult.InvalidReason;
        var vendor = await db.Vendors.SingleOrDefaultAsync(item => item.Id == vendorId, cancellationToken);
        if (vendor is null) return VendorReviewResult.NotFound;
        var owner = await db.VendorUsers.SingleOrDefaultAsync(member =>
            member.VendorId == vendor.Id && member.Role == "Owner", cancellationToken);
        if (owner is null) return VendorReviewResult.InvalidState;
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        await db.Database.ExecuteSqlInterpolatedAsync(
            $"SELECT 1 FROM identity.\"Users\" WHERE \"Id\" = {owner.UserId} FOR UPDATE", cancellationToken);
        await db.Database.ExecuteSqlInterpolatedAsync(
            $"SELECT 1 FROM vendors.\"Vendors\" WHERE \"Id\" = {vendorId} FOR UPDATE", cancellationToken);
        await db.Entry(vendor).ReloadAsync(cancellationToken);
        await db.Entry(owner).ReloadAsync(cancellationToken);
        if (db.Entry(vendor).State == EntityState.Detached) return VendorReviewResult.NotFound;
        if (db.Entry(owner).State == EntityState.Detached || owner.VendorId != vendorId || owner.Role != "Owner")
            return VendorReviewResult.InvalidState;
        if (vendor.Status is not (Submitted or "UnderReview")) return VendorReviewResult.InvalidState;
        if (approved && await db.PendingUploads.AnyAsync(upload => upload.TargetId == vendorId &&
                upload.Kind == PendingUploadQueue.Document && upload.Status == UploadScanStatus.Pending, cancellationToken))
            return VendorReviewResult.DocumentsIncomplete;
        var documents = await db.VendorDocuments.Where(document =>
                document.VendorId == vendorId && document.ScanStatus == UploadScanStatus.Clean)
            .ToListAsync(cancellationToken);
        if (approved && (RequiredDocumentTypes.Any(type => documents.All(document =>
                document.DocumentType != type || document.VerificationStatus != "Verified")) ||
            (!string.IsNullOrWhiteSpace(vendor.VatNumber) && documents.All(document =>
                document.DocumentType != "VatCertificate" || document.VerificationStatus != "Verified"))))
            return VendorReviewResult.DocumentsIncomplete;

        if (await identity.GetUserAsync(owner.UserId) is null) return VendorReviewResult.InvalidState;
        var now = DateTimeOffset.UtcNow;
        if (approved)
        {
            var roleUpdate = await identity.PromoteApplicantToVendorAsync(owner.UserId);
            if (roleUpdate is null) return VendorReviewResult.InvalidState;
            if (!roleUpdate.Value)
                throw new InvalidOperationException("The vendor applicant role could not be updated.");
            var request = await db.VendorRoleRequests.SingleOrDefaultAsync(item => item.UserId == owner.UserId,
                cancellationToken);
            if (request is not null) request.Status = Approved;
            vendor.Status = Approved;
            vendor.VerificationStatus = "Verified";
            vendor.ReviewReason = null;
            var draftStores = await db.Stores.Where(store =>
                store.VendorId == vendor.Id && store.Status == Draft).ToListAsync(cancellationToken);
            foreach (var store in draftStores)
            {
                store.Status = "Pending";
                store.UpdatedAt = now;
            }
        }
        else
        {
            vendor.Status = Rejected;
            vendor.VerificationStatus = Rejected;
            vendor.ReviewReason = reason!.Trim();
        }
        vendor.ReviewedBy = actorId;
        vendor.ReviewedAt = now;
        vendor.UpdatedAt = now;
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return VendorReviewResult.Success;
    }

    public async Task<VendorReviewResult> ReviewStoreAsync(
        Guid actorId, Guid storeId, bool approved, string? reason,
        CancellationToken cancellationToken)
    {
        if (!approved && (string.IsNullOrWhiteSpace(reason) || reason.Trim().Length < 10))
            return VendorReviewResult.InvalidReason;
        var store = await db.Stores.SingleOrDefaultAsync(item => item.Id == storeId, cancellationToken);
        if (store is null) return VendorReviewResult.NotFound;
        if (store.Status is not ("Draft" or "Pending" or "Rejected")) return VendorReviewResult.InvalidState;
        var vendorApproved = await db.Vendors.AnyAsync(vendor =>
            vendor.Id == store.VendorId && vendor.Status == Approved, cancellationToken);
        if (!vendorApproved) return VendorReviewResult.InvalidState;
        store.Status = approved ? Approved : Rejected;
        store.ReviewReason = approved ? null : reason!.Trim();
        store.ReviewedBy = actorId;
        store.ReviewedAt = DateTimeOffset.UtcNow;
        store.UpdatedAt = DateTimeOffset.UtcNow;
        await db.SaveChangesAsync(cancellationToken);
        return VendorReviewResult.Success;
    }

    public async Task<IReadOnlyList<VendorStoreResponse>> ListStoresAsync(
        string? status, CancellationToken cancellationToken)
    {
        var query = db.Stores.AsNoTracking();
        if (!string.IsNullOrWhiteSpace(status)) query = query.Where(store => store.Status == status);
        return await StoreResponsesAsync(query.OrderBy(store => store.Name), cancellationToken);
    }

    private Task<Vendor?> GetOwnedVendorAsync(Guid userId, CancellationToken cancellationToken) =>
        db.VendorUsers.Where(member => member.UserId == userId && member.Status == "Active")
            .Select(member => member.VendorId)
            .Join(db.Vendors, id => id, vendor => vendor.Id, (_, vendor) => vendor)
            .SingleOrDefaultAsync(cancellationToken);

    private async Task<VendorApplicationResponse> ApplicationResponseAsync(
        Vendor vendor, CancellationToken cancellationToken)
    {
        var documents = await DocumentSummariesAsync(vendor.Id, cancellationToken);
        var firstStore = await db.Stores.AsNoTracking().Where(store => store.VendorId == vendor.Id)
            .OrderBy(store => store.CreatedAt).FirstOrDefaultAsync(cancellationToken);
        var responseStore = firstStore is null ? null : await StoreResponseAsync(firstStore, cancellationToken);
        return new VendorApplicationResponse(vendor.Id, vendor.Status, vendor.VerificationStatus,
            vendor.BusinessName, vendor.TradingName, vendor.RegistrationNumber, vendor.VatNumber,
            vendor.BusinessType, vendor.ContactPerson, vendor.Email, vendor.PhoneNumber, vendor.BusinessAddress,
            vendor.City, vendor.Province, vendor.ReviewReason, vendor.SubmittedAt, documents, responseStore);
    }

    private async Task<IReadOnlyList<VendorDocumentSummary>> DocumentSummariesAsync(
        Guid vendorId, CancellationToken cancellationToken)
    {
        var documents = (await db.VendorDocuments.AsNoTracking().Where(document => document.VendorId == vendorId)
                .OrderBy(document => document.DocumentType).ToListAsync(cancellationToken))
            .Select(ToSummary).ToList();
        var pendingDocuments = await db.PendingUploads.AsNoTracking().Where(upload => upload.TargetId == vendorId &&
               upload.Kind == PendingUploadQueue.Document)
            .OrderBy(upload => upload.CreatedAt).ToListAsync(cancellationToken);
        foreach (var pending in pendingDocuments)
        {
            documents.RemoveAll(document => document.DocumentType == pending.DocumentType);
            documents.Add(new VendorDocumentSummary(pending.Id, pending.DocumentType!, pending.FileName, "Pending",
               pending.CreatedAt, null, pending.Status));
        }
        return documents;
    }

    private async Task SaveFirstStoreDraftAsync(
        Vendor vendor, VendorStoreDraftRequest request, DateTimeOffset now, CancellationToken cancellationToken)
    {
        var store = await db.Stores.Where(item => item.VendorId == vendor.Id)
            .OrderBy(item => item.CreatedAt).FirstOrDefaultAsync(cancellationToken);
        if (store is null)
        {
            store = new Store
            {
                Id = Guid.NewGuid(), VendorId = vendor.Id, Name = string.Empty, Slug = CreateSlug(Guid.NewGuid().ToString()),
                Address = string.Empty, City = string.Empty, Province = string.Empty, PhoneNumber = string.Empty,
                MainCategory = string.Empty, Status = "Draft", CreatedAt = now
            };
            db.Stores.Add(store);
        }
        store.Name = Clean(request.Name);
        store.Slug = CreateSlug($"{request.Name}-{store.Id:N}");
        store.Address = Clean(request.Address);
        store.City = Clean(request.City);
        store.Province = Clean(request.Province);
        store.PostalCode = CleanNullable(request.PostalCode);
        store.PhoneNumber = Clean(request.PhoneNumber);
        store.MainCategory = Clean(request.MainCategory);
        store.CollectionEnabled = request.CollectionEnabled ?? false;
        if (request.OperatingHours is not null)
            store.OperatingHours = JsonSerializer.Serialize(request.OperatingHours);
        store.Status = "Draft";
        store.UpdatedAt = now;
        if (store.CreatedAt == default) store.CreatedAt = now;
        if (request.ServiceAreas is not null)
        {
            var existingAreas = await db.StoreServiceAreas.Where(area => area.StoreId == store.Id)
                .ToListAsync(cancellationToken);
            db.StoreServiceAreas.RemoveRange(existingAreas);
            if (request.ServiceAreas.Count > 0)
                AddServiceAreas(store, request.ServiceAreas);
        }
    }

    private async Task<IReadOnlyList<VendorStoreResponse>> StoreResponsesAsync(
        IQueryable<Store> stores, CancellationToken cancellationToken)
    {
        var storeList = await stores.OrderBy(store => store.Name).ToListAsync(cancellationToken);
        var storeIds = storeList.Select(store => store.Id).ToArray();
        var areas = await db.StoreServiceAreas.AsNoTracking().Where(area =>
                storeIds.Contains(area.StoreId) && area.IsActive)
            .OrderBy(area => area.AreaType).ThenBy(area => area.AreaValue)
            .ToListAsync(cancellationToken);
        return storeList.Select(store => ToStoreResponse(store,
            areas.Where(area => area.StoreId == store.Id))).ToArray();
    }

    private async Task<VendorStoreResponse> StoreResponseAsync(Store store, CancellationToken cancellationToken)
    {
        var areas = await db.StoreServiceAreas.AsNoTracking().Where(area =>
                area.StoreId == store.Id && area.IsActive)
            .OrderBy(area => area.AreaType).ThenBy(area => area.AreaValue)
            .ToListAsync(cancellationToken);
        return ToStoreResponse(store, areas);
    }

    private static VendorStoreResponse ToStoreResponse(Store store, IEnumerable<StoreServiceArea> areas) =>
        new(store.Id, store.Name, store.Address, store.City, store.Province, store.PostalCode, store.PhoneNumber,
            store.MainCategory, store.CollectionEnabled, store.Status, store.ReviewReason,
            JsonSerializer.Deserialize<IReadOnlyDictionary<string, StoreOpeningHours>>(store.OperatingHours) ??
                new Dictionary<string, StoreOpeningHours>(),
            areas.Select(area => new StoreServiceAreaRequest(area.AreaType, area.AreaValue)).ToArray());

    private static VendorDocumentSummary ToSummary(VendorDocument document) =>
        new(document.Id, document.DocumentType, document.FileName, document.VerificationStatus,
            document.SubmittedAt, document.ReviewNote, document.ScanStatus);

    private static bool IsDocumentType(string type) =>
        type is "BusinessRegistration" or "VatCertificate" or "BankConfirmation" or "AuthorizedPersonId";

    private static bool ValidAreas(IReadOnlyList<StoreServiceAreaRequest> areas) =>
        areas.Count > 0 && areas.All(area =>
            area.AreaType is "Province" or "City" or "Suburb" or "PostalCode" or "RadiusKm" &&
            !string.IsNullOrWhiteSpace(area.AreaValue) &&
            (area.AreaType != "RadiusKm" ||
             (decimal.TryParse(area.AreaValue, System.Globalization.NumberStyles.AllowDecimalPoint,
                 System.Globalization.CultureInfo.InvariantCulture, out var radius) && radius > 0))) &&
        areas.Select(area => $"{area.AreaType}:{area.AreaValue.Trim()}").Distinct(StringComparer.OrdinalIgnoreCase).Count() ==
            areas.Count;

    private static bool ValidOperatingHours(IReadOnlyDictionary<string, StoreOpeningHours> hours)
    {
        string[] days = ["Monday", "Tuesday", "Wednesday", "Thursday", "Friday", "Saturday", "Sunday"];
        return hours.Count <= days.Length && hours.All(pair =>
            days.Contains(pair.Key, StringComparer.OrdinalIgnoreCase) &&
            (pair.Value.Closed || (TimeOnly.TryParseExact(pair.Value.OpensAt, "HH:mm", out var opensAt) &&
                TimeOnly.TryParseExact(pair.Value.ClosesAt, "HH:mm", out var closesAt) && opensAt < closesAt)));
    }

    private void AddServiceAreas(Store store, IReadOnlyList<StoreServiceAreaRequest> areas)
    {
        foreach (var area in areas)
            db.StoreServiceAreas.Add(new StoreServiceArea
            {
                Id = Guid.NewGuid(),
                StoreId = store.Id,
                AreaType = area.AreaType,
                AreaValue = area.AreaValue.Trim(),
                IsActive = true
            });
    }

    private static string Clean(string? value) => value?.Trim() ?? string.Empty;
    private static string? CleanNullable(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private static string CreateSlug(string value)
    {
        var normalized = value.Normalize(NormalizationForm.FormD);
        var builder = new StringBuilder(normalized.Length);
        foreach (var character in normalized)
        {
            if (char.GetUnicodeCategory(character) == System.Globalization.UnicodeCategory.NonSpacingMark)
                continue;
            if (char.IsLetterOrDigit(character)) builder.Append(char.ToLowerInvariant(character));
            else if (builder.Length > 0 && builder[^1] != '-') builder.Append('-');
        }
        var slug = builder.ToString().Trim('-');
        if (slug.Length == 0) slug = "store";
        slug = slug[..Math.Min(slug.Length, 125)];
        return $"{slug}-{Guid.NewGuid():N}"[..Math.Min(slug.Length + 9, 140)];
    }
}
