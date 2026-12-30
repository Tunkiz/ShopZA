using Microsoft.EntityFrameworkCore;
using ShopZa.Application.Catalogue;
using ShopZa.Contracts.Catalogue;
using ShopZa.Infrastructure.Persistence;
using ShopZa.Infrastructure.Uploads;

namespace ShopZa.Infrastructure.Catalogue;

public sealed class CatalogueService(
    ShopZaDbContext db,
    ProductImageStorage imageStorage,
    PendingUploadQueue uploadQueue) : ICatalogueService
{
    private const string Draft = "Draft";
    private const string Pending = "Pending approval";
    private const string Approved = "Approved";
    private const string Rejected = "Rejected";
    private const string Archived = "Archived";
    private const int MaximumProductImages = 6;

    public async Task<IReadOnlyList<CategoryResponse>> ListCategoriesAsync(
        bool activeOnly, CancellationToken cancellationToken)
    {
        var query = db.Categories.AsNoTracking();
        if (activeOnly) query = query.Where(category => category.IsActive);
        return await query.OrderBy(category => category.ParentCategoryId)
            .ThenBy(category => category.DisplayOrder).ThenBy(category => category.Name)
            .Select(category => new CategoryResponse(category.Id, category.ParentCategoryId, category.Name,
                category.Description, category.Slug, category.IsActive, category.DisplayOrder))
            .ToListAsync(cancellationToken);
    }

    public async Task<CategoryResponse?> CreateCategoryAsync(
        CategoryRequest request, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(request.Name) || request.Name.Trim().Length < 2 ||
            request.ParentCategoryId == Guid.Empty ||
            (request.ParentCategoryId is { } parentId &&
             !await db.Categories.AnyAsync(category => category.Id == parentId && category.IsActive, cancellationToken)))
            return null;
        var name = Clean(request.Name);
        var slug = Slugify(name);
        if (await db.Categories.AnyAsync(category => category.Slug == slug, cancellationToken)) return null;
        var category = new Category
        {
            Id = Guid.NewGuid(),
            ParentCategoryId = request.ParentCategoryId,
            Name = name,
            Description = CleanNullable(request.Description),
            Slug = slug,
            IsActive = request.IsActive,
            DisplayOrder = request.DisplayOrder
        };
        db.Categories.Add(category);
        await db.SaveChangesAsync(cancellationToken);
        return ToResponse(category);
    }

    public async Task<CategoryResponse?> UpdateCategoryAsync(
        Guid categoryId, CategoryRequest request, CancellationToken cancellationToken)
    {
        var category = await db.Categories.SingleOrDefaultAsync(item => item.Id == categoryId, cancellationToken);
        if (category is null || string.IsNullOrWhiteSpace(request.Name) || request.Name.Trim().Length < 2 ||
            request.ParentCategoryId == categoryId || request.ParentCategoryId == Guid.Empty)
            return null;
        if (request.ParentCategoryId is { } parentId)
        {
            var parent = await db.Categories.SingleOrDefaultAsync(item => item.Id == parentId, cancellationToken);
            if (parent is null || !parent.IsActive || await CreatesCategoryCycleAsync(categoryId, parentId, cancellationToken))
                return null;
        }
        var name = Clean(request.Name);
        var slug = Slugify(name);
        if (await db.Categories.AnyAsync(item => item.Id != categoryId && item.Slug == slug, cancellationToken))
            return null;
        category.ParentCategoryId = request.ParentCategoryId;
        category.Name = name;
        category.Description = CleanNullable(request.Description);
        category.Slug = slug;
        category.IsActive = request.IsActive;
        category.DisplayOrder = request.DisplayOrder;
        await db.SaveChangesAsync(cancellationToken);
        return ToResponse(category);
    }

    public async Task<IReadOnlyList<VendorProductResponse>> ListVendorProductsAsync(
        Guid userId, string? status, CancellationToken cancellationToken)
    {
        var vendor = await GetApprovedVendorAsync(userId, cancellationToken);
        if (vendor is null) return [];
        var query = db.Products.AsNoTracking().Where(product =>
            db.Stores.Any(store => store.Id == product.StoreId && store.VendorId == vendor.Id));
        if (!string.IsNullOrWhiteSpace(status)) query = query.Where(product => product.Status == status);
        var products = await query.OrderByDescending(product => product.UpdatedAt).Take(200)
            .ToListAsync(cancellationToken);
        var responses = new List<VendorProductResponse>(products.Count);
        foreach (var product in products)
            responses.Add(await VendorProductResponseAsync(product, cancellationToken));
        return responses;
    }

    public async Task<VendorProductResponse?> GetVendorProductAsync(
        Guid userId, Guid productId, CancellationToken cancellationToken)
    {
        var vendor = await GetApprovedVendorAsync(userId, cancellationToken);
        if (vendor is null) return null;
        var product = await db.Products.AsNoTracking().SingleOrDefaultAsync(item =>
            item.Id == productId && db.Stores.Any(store =>
                store.Id == item.StoreId && store.VendorId == vendor.Id), cancellationToken);
        return product is null ? null : await VendorProductResponseAsync(product, cancellationToken);
    }

    public async Task<VendorProductResponse?> CreateProductAsync(
        Guid userId, ProductSaveRequest request, CancellationToken cancellationToken)
    {
        if (!ValidProduct(request)) return null;
        var vendor = await GetApprovedVendorAsync(userId, cancellationToken);
        if (vendor is null || !await IsApprovedStoreAsync(vendor.Id, request.StoreId, cancellationToken) ||
            !await db.Categories.AnyAsync(category => category.Id == request.CategoryId && category.IsActive, cancellationToken) ||
            await db.Products.AnyAsync(product => product.StoreId == request.StoreId &&
                product.Sku == Clean(request.Sku), cancellationToken))
            return null;
        var now = DateTimeOffset.UtcNow;
        var product = new Product
        {
            Id = Guid.NewGuid(),
            StoreId = request.StoreId,
            CategoryId = request.CategoryId,
            Name = Clean(request.Name),
            Slug = await UniqueProductSlugAsync(request.Name, null, cancellationToken),
            Description = Clean(request.Description),
            Sku = Clean(request.Sku),
            Gtin = CleanNullable(request.Gtin),
            Brand = CleanNullable(request.Brand),
            Price = request.Price,
            CompareAtPrice = request.CompareAtPrice,
            WeightKg = request.WeightKg,
            PackedLengthCm = request.PackedLengthCm,
            PackedWidthCm = request.PackedWidthCm,
            PackedHeightCm = request.PackedHeightCm,
            CollectionOnly = request.CollectionOnly,
            VatCategory = request.VatCategory,
            Status = Draft,
            CreatedAt = now,
            UpdatedAt = now
        };
        db.Products.Add(product);
        db.InventoryItems.Add(new InventoryItem
        {
            Id = Guid.NewGuid(),
            ProductId = product.Id,
            StoreId = product.StoreId,
            PhysicalQuantity = 0,
            ReservedQuantity = 0,
            UpdatedAt = now
        });
        await db.SaveChangesAsync(cancellationToken);
        return await VendorProductResponseAsync(product, cancellationToken);
    }

    public async Task<VendorProductResponse?> UpdateProductAsync(
        Guid userId, Guid productId, ProductSaveRequest request, CancellationToken cancellationToken)
    {
        if (!ValidProduct(request)) return null;
        var vendor = await GetApprovedVendorAsync(userId, cancellationToken);
        if (vendor is null) return null;
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        await LockProductAsync(productId, cancellationToken);
        var product = await db.Products.SingleOrDefaultAsync(item => item.Id == productId &&
            db.Stores.Any(store => store.Id == item.StoreId && store.VendorId == vendor.Id), cancellationToken);
        if (product is not null) await db.Entry(product).ReloadAsync(cancellationToken);
        if (product is not null && db.Entry(product).State == EntityState.Detached) return null;
        if (product is null || product.Status is Pending or Archived or "Suspended" ||
            request.StoreId != product.StoreId ||
            !await IsApprovedStoreAsync(vendor.Id, request.StoreId, cancellationToken) ||
            !await db.Categories.AnyAsync(category => category.Id == request.CategoryId && category.IsActive, cancellationToken) ||
            await db.Products.AnyAsync(item => item.Id != productId && item.StoreId == request.StoreId &&
                item.Sku == Clean(request.Sku), cancellationToken))
            return null;

        var identityChanged = product.Name != Clean(request.Name) ||
            product.Description != Clean(request.Description) ||
            product.Sku != Clean(request.Sku) ||
            product.Gtin != CleanNullable(request.Gtin) ||
            product.Brand != CleanNullable(request.Brand) ||
            product.CategoryId != request.CategoryId ||
            product.VatCategory != request.VatCategory;
        product.Name = Clean(request.Name);
        product.Slug = await UniqueProductSlugAsync(request.Name, productId, cancellationToken);
        product.Description = Clean(request.Description);
        product.Sku = Clean(request.Sku);
        product.Gtin = CleanNullable(request.Gtin);
        product.Brand = CleanNullable(request.Brand);
        product.CategoryId = request.CategoryId;
        if (product.ProductGroupId is { } currentGroupId)
        {
            var group = await db.ProductGroups.AsNoTracking()
                .SingleOrDefaultAsync(item => item.Id == currentGroupId, cancellationToken);
            if (group is null || group.CategoryId != request.CategoryId ||
                (group.Gtin is not null && product.Gtin is not null && group.Gtin != product.Gtin))
                product.ProductGroupId = null;
        }
        product.Price = request.Price;
        product.CompareAtPrice = request.CompareAtPrice;
        product.WeightKg = request.WeightKg;
        product.PackedLengthCm = request.PackedLengthCm;
        product.PackedWidthCm = request.PackedWidthCm;
        product.PackedHeightCm = request.PackedHeightCm;
        product.CollectionOnly = request.CollectionOnly;
        product.VatCategory = request.VatCategory;
        if (product.Status == Rejected)
        {
            product.Status = Draft;
            product.ReviewReason = null;
            product.ReviewedBy = null;
            product.ReviewedAt = null;
        }
        else if (product.Status == Approved && identityChanged)
        {
            product.Status = Pending;
            product.ReviewReason = null;
            product.ReviewedBy = null;
            product.ReviewedAt = null;
        }
        product.UpdatedAt = DateTimeOffset.UtcNow;
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return await VendorProductResponseAsync(product, cancellationToken);
    }

    public async Task<CatalogueResult> SubmitProductAsync(
        Guid userId, Guid productId, CancellationToken cancellationToken)
    {
        var vendor = await GetApprovedVendorAsync(userId, cancellationToken);
        if (vendor is null) return CatalogueResult.Forbidden;
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        await LockProductAsync(productId, cancellationToken);
        var product = await db.Products.SingleOrDefaultAsync(item => item.Id == productId &&
            db.Stores.Any(store => store.Id == item.StoreId && store.VendorId == vendor.Id), cancellationToken);
        if (product is null) return CatalogueResult.NotFound;
        await db.Entry(product).ReloadAsync(cancellationToken);
        if (db.Entry(product).State == EntityState.Detached) return CatalogueResult.NotFound;
        if (product.Status is not (Draft or Rejected)) return CatalogueResult.InvalidState;
        if (!await IsApprovedStoreAsync(vendor.Id, product.StoreId, cancellationToken) ||
            !await db.Categories.AnyAsync(category => category.Id == product.CategoryId && category.IsActive, cancellationToken))
            return CatalogueResult.InvalidState;
        if (!await db.ProductImages.AnyAsync(image =>
                image.ProductId == product.Id && image.ScanStatus == UploadScanStatus.Clean, cancellationToken))
            return CatalogueResult.ImagesIncomplete;
        if (await db.PendingUploads.AnyAsync(upload => upload.TargetId == productId &&
                upload.Kind == PendingUploadQueue.Image && upload.Status == UploadScanStatus.Pending, cancellationToken))
            return CatalogueResult.ImagesIncomplete;
        if (!product.CollectionOnly && !HasParcelDetails(product))
            return CatalogueResult.ParcelDetailsIncomplete;
        product.Status = Pending;
        product.ReviewReason = null;
        product.ReviewedBy = null;
        product.ReviewedAt = null;
        product.UpdatedAt = DateTimeOffset.UtcNow;
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return CatalogueResult.Success;
    }

    public async Task<CatalogueResult> ArchiveProductAsync(
        Guid userId, Guid productId, CancellationToken cancellationToken)
    {
        var vendor = await GetApprovedVendorAsync(userId, cancellationToken);
        if (vendor is null) return CatalogueResult.Forbidden;
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        await LockProductAsync(productId, cancellationToken);
        var product = await db.Products.SingleOrDefaultAsync(item => item.Id == productId &&
            db.Stores.Any(store => store.Id == item.StoreId && store.VendorId == vendor.Id), cancellationToken);
        if (product is null) return CatalogueResult.NotFound;
        await db.Entry(product).ReloadAsync(cancellationToken);
        if (db.Entry(product).State == EntityState.Detached) return CatalogueResult.NotFound;
        if (product.Status == Archived) return CatalogueResult.InvalidState;
        product.Status = Archived;
        product.UpdatedAt = DateTimeOffset.UtcNow;
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return CatalogueResult.Success;
    }

    public async Task<ProductImageResponse?> UploadProductImageAsync(
        Guid userId, Guid productId, string fileName, string contentType, long sizeBytes,
        Stream content, CancellationToken cancellationToken)
    {
        if (sizeBytes is <= 0 or > 5 * 1024 * 1024) return null;
        var vendor = await GetApprovedVendorAsync(userId, cancellationToken);
        if (vendor is null) return null;
        var product = await db.Products.SingleOrDefaultAsync(item => item.Id == productId &&
            db.Stores.Any(store => store.Id == item.StoreId && store.VendorId == vendor.Id), cancellationToken);
        if (product is null || product.Status is Pending or Archived or "Suspended") return null;
        var imageCount = await db.ProductImages.CountAsync(image => image.ProductId == productId, cancellationToken);
        var failedImage = await db.ProductImages.Where(image => image.ProductId == productId &&
                image.ScanStatus == UploadScanStatus.Failed)
            .OrderBy(image => image.DisplayOrder).FirstOrDefaultAsync(cancellationToken);
        if (imageCount >= MaximumProductImages && failedImage is null) return null;
        var safeFileName = Path.GetFileName(fileName);
        if (string.IsNullOrWhiteSpace(safeFileName) || safeFileName.Length > 255 ||
            safeFileName.Any(char.IsControl))
            return null;

        await using var buffer = await PendingUploadQueue.BufferAsync(content, cancellationToken);
        ProcessedUpload prepared;
        try
        {
            prepared = await imageStorage.PrepareAsync(buffer, cancellationToken);
        }
        catch (UploadScannerUnavailableException)
        {
            buffer.Position = 0;
            var pending = await uploadQueue.EnqueueAsync(userId, productId, PendingUploadQueue.Image, safeFileName,
                contentType, null, failedImage?.StorageReference, buffer, cancellationToken);
            return new ProductImageResponse(pending.Id, null, imageCount, imageCount == 0,
                UploadScanStatus.Pending);
        }
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        var committing = false;
        string? storedReference = null;
        string? oldReference = null;
        ProductImage image;
        try
        {
            await UploadStorageLock.AcquireSharedAsync(db, cancellationToken);
            var stored = await imageStorage.StoreAsync(prepared, cancellationToken);
            storedReference = stored.Reference;
            await LockProductAsync(productId, cancellationToken);
            await db.Entry(product).ReloadAsync(cancellationToken);
            var stillOwned = await (from store in db.Stores
                join owner in db.Vendors on store.VendorId equals owner.Id
                join member in db.VendorUsers on owner.Id equals member.VendorId
                where store.Id == product.StoreId && owner.Status == Approved &&
                      member.UserId == userId && member.Status == "Active"
                select member.Id).AnyAsync(cancellationToken);
            imageCount = await db.ProductImages.CountAsync(item => item.ProductId == productId, cancellationToken);
            var pendingNew = await db.PendingUploads.CountAsync(item => item.TargetId == productId &&
                item.Kind == PendingUploadQueue.Image && item.ExpectedReference == null &&
                item.Status == UploadScanStatus.Pending, cancellationToken);
            var currentFailed = await db.ProductImages.AsNoTracking().Where(item => item.ProductId == productId &&
                    item.ScanStatus == UploadScanStatus.Failed)
                .OrderBy(item => item.DisplayOrder).FirstOrDefaultAsync(cancellationToken);
            var sameFailed = failedImage?.Id == currentFailed?.Id &&
                failedImage?.StorageReference == currentFailed?.StorageReference;
            var replacementPending = currentFailed is not null && await db.PendingUploads.AnyAsync(item =>
                item.TargetId == productId && item.Kind == PendingUploadQueue.Image &&
                item.ExpectedReference == currentFailed.StorageReference && item.Status == UploadScanStatus.Pending,
                cancellationToken);
            if (db.Entry(product).State == EntityState.Detached || !stillOwned ||
                product.Status is Pending or Archived or "Suspended" || !sameFailed || replacementPending ||
                (currentFailed is null && imageCount + pendingNew >= MaximumProductImages))
            {
                await transaction.RollbackAsync(cancellationToken);
                await imageStorage.DeleteAsync(stored.Reference);
                return null;
            }
            if (currentFailed is not null)
            {
                oldReference = currentFailed.StorageReference;
                var updated = await db.ProductImages.Where(item => item.Id == currentFailed.Id &&
                        item.ScanStatus == UploadScanStatus.Failed && item.StorageReference == oldReference)
                    .ExecuteUpdateAsync(setters => setters
                        .SetProperty(item => item.StorageReference, stored.Reference)
                        .SetProperty(item => item.ContentType, stored.ContentType)
                        .SetProperty(item => item.ScanStatus, UploadScanStatus.Clean), cancellationToken);
                if (updated != 1) throw new InvalidOperationException("The failed image changed during replacement.");
                image = currentFailed;
            }
            else
            {
                image = new ProductImage
                {
                    Id = Guid.NewGuid(), ProductId = productId, StorageReference = stored.Reference,
                    ContentType = stored.ContentType, ScanStatus = UploadScanStatus.Clean,
                    DisplayOrder = imageCount, IsPrimary = imageCount == 0
                };
                db.ProductImages.Add(image);
            }
            await db.PendingUploads.Where(upload => upload.TargetId == productId &&
                    upload.Kind == PendingUploadQueue.Image && upload.ExpectedReference == oldReference &&
                    upload.Status == UploadScanStatus.Failed).ExecuteDeleteAsync(cancellationToken);
            if (product.Status == Approved)
            {
                product.Status = Pending;
                product.ReviewReason = null;
                product.ReviewedBy = null;
                product.ReviewedAt = null;
            }
            product.UpdatedAt = DateTimeOffset.UtcNow;
            await db.SaveChangesAsync(cancellationToken);
            committing = true;
            await transaction.CommitAsync(cancellationToken);
        }
        catch
        {
            if (!committing && storedReference is not null) await imageStorage.DeleteAsync(storedReference);
            throw;
        }
        if (oldReference is not null) await imageStorage.DeleteAsync(oldReference);
        return new ProductImageResponse(image.Id, VendorImageUrl(productId, image.Id),
            image.DisplayOrder, image.IsPrimary, UploadScanStatus.Clean);
    }

    public async Task<ProductImageFile?> OpenVendorImageAsync(
        Guid userId, Guid productId, Guid imageId, CancellationToken cancellationToken)
    {
        var vendor = await GetApprovedVendorAsync(userId, cancellationToken);
        if (vendor is null || !await db.Products.AnyAsync(product => product.Id == productId &&
                db.Stores.Any(store => store.Id == product.StoreId && store.VendorId == vendor.Id),
                cancellationToken))
            return null;
        return await OpenImageAsync(productId, imageId, cancellationToken);
    }

    public Task<ProductImageFile?> OpenAdminImageAsync(
        Guid productId, Guid imageId, CancellationToken cancellationToken) =>
        OpenImageAsync(productId, imageId, cancellationToken);

    public async Task<ProductImageFile?> OpenPublicImageAsync(
        Guid productId, Guid imageId, CancellationToken cancellationToken)
    {
        var isPublic = await db.Products.AnyAsync(product => product.Id == productId && product.Status == Approved &&
            db.Categories.Any(category => category.Id == product.CategoryId && category.IsActive) &&
            db.Stores.Any(store => store.Id == product.StoreId && store.Status == Approved &&
                db.Vendors.Any(vendor => vendor.Id == store.VendorId && vendor.Status == Approved)),
            cancellationToken);
        return isPublic ? await OpenImageAsync(productId, imageId, cancellationToken) : null;
    }

    public async Task<IReadOnlyList<InventoryResponse>> ListInventoryAsync(
        Guid userId, CancellationToken cancellationToken)
    {
        var vendor = await GetApprovedVendorAsync(userId, cancellationToken);
        if (vendor is null) return [];
        return await (from item in db.InventoryItems.AsNoTracking()
            join product in db.Products.AsNoTracking() on item.ProductId equals product.Id
            join store in db.Stores.AsNoTracking() on item.StoreId equals store.Id
            where store.VendorId == vendor.Id && store.Status == Approved &&
                  product.Status == Approved && item.VariantId == null
            orderby store.Name, product.Name
            select new InventoryResponse(item.Id, product.Id, store.Id, store.Name, product.Name, product.Gtin,
                product.Price, item.PhysicalQuantity, item.ReservedQuantity,
                item.PhysicalQuantity - item.ReservedQuantity, product.Status, item.UpdatedAt))
            .ToListAsync(cancellationToken);
    }

    public async Task<CatalogueResult> UpdateInventoryAsync(
        Guid userId, Guid inventoryId, InventoryUpdateRequest request, CancellationToken cancellationToken)
    {
        var vendor = await GetApprovedVendorAsync(userId, cancellationToken);
        if (vendor is null) return CatalogueResult.Forbidden;
        var item = await db.InventoryItems.SingleOrDefaultAsync(inventory => inventory.Id == inventoryId &&
            inventory.VariantId == null &&
            db.Stores.Any(store => store.Id == inventory.StoreId && store.VendorId == vendor.Id &&
                store.Status == Approved), cancellationToken);
        if (item is null) return CatalogueResult.NotFound;
        var product = await db.Products.SingleOrDefaultAsync(value =>
            value.Id == item.ProductId && value.Status == Approved, cancellationToken);
        if (product is null) return CatalogueResult.InvalidState;
        var quantityChanged = item.PhysicalQuantity != request.PhysicalQuantity;
        if (quantityChanged && (string.IsNullOrWhiteSpace(request.Reason) || request.Reason.Trim().Length < 10))
            return CatalogueResult.InvalidReason;
        if (request.PhysicalQuantity < item.ReservedQuantity) return CatalogueResult.InvalidInput;

        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        var now = DateTimeOffset.UtcNow;
        if (quantityChanged)
        {
            db.StockMovements.Add(new StockMovement
            {
                Id = Guid.NewGuid(),
                InventoryItemId = item.Id,
                MovementType = "Adjustment",
                Quantity = request.PhysicalQuantity - item.PhysicalQuantity,
                Reference = request.Reason!.Trim(),
                CreatedAt = now,
                CreatedBy = userId
            });
            item.PhysicalQuantity = request.PhysicalQuantity;
            item.UpdatedAt = now;
        }
        product.Price = request.Price;
        product.UpdatedAt = now;
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return CatalogueResult.Success;
    }

    public async Task<IReadOnlyList<AdminProductResponse>> ListAdminProductsAsync(
        string? status, CancellationToken cancellationToken)
    {
        var query = db.Products.AsNoTracking();
        if (!string.IsNullOrWhiteSpace(status)) query = query.Where(product => product.Status == status);
        var products = await query.OrderBy(product => product.Status == Pending ? 0 : 1)
            .ThenByDescending(product => product.UpdatedAt).Take(200).ToListAsync(cancellationToken);
        var responses = new List<AdminProductResponse>(products.Count);
        foreach (var product in products)
        {
            var store = await db.Stores.AsNoTracking().SingleOrDefaultAsync(item => item.Id == product.StoreId, cancellationToken);
            var vendor = store is null
                ? null
                : await db.Vendors.AsNoTracking().SingleOrDefaultAsync(item => item.Id == store.VendorId, cancellationToken);
            var category = await db.Categories.AsNoTracking()
                .SingleOrDefaultAsync(item => item.Id == product.CategoryId, cancellationToken);
            var suggested = await SuggestedGroupAsync(product, cancellationToken);
            responses.Add(new AdminProductResponse(product.Id, product.StoreId, store?.Name ?? string.Empty,
                vendor?.TradingName ?? string.Empty, product.CategoryId, category?.Name ?? string.Empty,
                product.ProductGroupId, suggested?.Id, suggested?.Name, product.Name, product.Sku, product.Gtin,
                product.Price, product.Status, product.ReviewReason,
                await ImageResponsesAsync(product.Id, admin: true, cancellationToken), product.UpdatedAt,
                product.WeightKg, product.PackedLengthCm, product.PackedWidthCm, product.PackedHeightCm,
                product.CollectionOnly, HasParcelDetails(product)));
        }
        return responses;
    }

    public Task<int> CountApprovedProductsMissingParcelDetailsAsync(CancellationToken cancellationToken) =>
        db.Products.CountAsync(product => product.Status == Approved && !product.CollectionOnly &&
            (product.WeightKg == null || product.PackedLengthCm == null ||
             product.PackedWidthCm == null || product.PackedHeightCm == null), cancellationToken);

    public async Task<CatalogueResult> ReviewProductAsync(
        Guid actorId, Guid productId, bool approved, string? reason, CancellationToken cancellationToken)
    {
        if (!approved && (string.IsNullOrWhiteSpace(reason) || reason.Trim().Length < 10))
            return CatalogueResult.InvalidReason;
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        await LockProductAsync(productId, cancellationToken);
        var product = await db.Products.SingleOrDefaultAsync(item => item.Id == productId, cancellationToken);
        if (product is null) return CatalogueResult.NotFound;
        await db.Entry(product).ReloadAsync(cancellationToken);
        if (db.Entry(product).State == EntityState.Detached) return CatalogueResult.NotFound;
        if (product.Status != Pending) return CatalogueResult.InvalidState;
        if (approved && (!await db.Categories.AnyAsync(category =>
                category.Id == product.CategoryId && category.IsActive, cancellationToken) ||
            !await db.Stores.AnyAsync(store => store.Id == product.StoreId && store.Status == Approved &&
                db.Vendors.Any(vendor => vendor.Id == store.VendorId && vendor.Status == Approved),
                cancellationToken) ||
            !await db.ProductImages.AnyAsync(image =>
                image.ProductId == productId && image.ScanStatus == UploadScanStatus.Clean, cancellationToken) ||
            await db.PendingUploads.AnyAsync(upload => upload.TargetId == productId &&
                upload.Kind == PendingUploadQueue.Image && upload.Status == UploadScanStatus.Pending, cancellationToken) ||
            (!product.CollectionOnly && !HasParcelDetails(product))))
            return CatalogueResult.InvalidState;
        product.Status = approved ? Approved : Rejected;
        product.ReviewReason = approved ? null : reason!.Trim();
        product.ReviewedBy = actorId;
        product.ReviewedAt = DateTimeOffset.UtcNow;
        product.UpdatedAt = DateTimeOffset.UtcNow;
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return CatalogueResult.Success;
    }

    public async Task<IReadOnlyList<ProductGroupResponse>> ListProductGroupsAsync(
        CancellationToken cancellationToken)
    {
        var groups = await db.ProductGroups.AsNoTracking().OrderBy(group => group.Name).ToListAsync(cancellationToken);
        var responses = new List<ProductGroupResponse>(groups.Count);
        foreach (var group in groups)
        {
            var categoryName = await db.Categories.AsNoTracking().Where(category => category.Id == group.CategoryId)
                .Select(category => category.Name).SingleOrDefaultAsync(cancellationToken) ?? string.Empty;
            var count = await db.Products.CountAsync(product => product.ProductGroupId == group.Id, cancellationToken);
            responses.Add(new ProductGroupResponse(group.Id, group.Name, group.Gtin, group.CategoryId,
                categoryName, count, group.CreatedAt));
        }
        return responses;
    }

    public async Task<ProductGroupResponse?> CreateProductGroupAsync(
        ProductGroupRequest request, CancellationToken cancellationToken)
    {
        if (!ValidGtin(request.Gtin) ||
            !await db.Categories.AnyAsync(category => category.Id == request.CategoryId, cancellationToken) ||
            (request.Gtin is not null && await db.ProductGroups.AnyAsync(group =>
                group.Gtin == request.Gtin.Trim(), cancellationToken)))
            return null;
        var group = new ProductGroup
        {
            Id = Guid.NewGuid(),
            Name = Clean(request.Name),
            Gtin = CleanNullable(request.Gtin),
            CategoryId = request.CategoryId,
            CreatedAt = DateTimeOffset.UtcNow
        };
        db.ProductGroups.Add(group);
        await db.SaveChangesAsync(cancellationToken);
        return await ProductGroupResponseAsync(group, cancellationToken);
    }

    public async Task<ProductGroupResponse?> UpdateProductGroupAsync(
        Guid groupId, ProductGroupRequest request, CancellationToken cancellationToken)
    {
        var group = await db.ProductGroups.SingleOrDefaultAsync(item => item.Id == groupId, cancellationToken);
        if (group is null || string.IsNullOrWhiteSpace(request.Name) || request.Name.Trim().Length < 2 ||
            !ValidGtin(request.Gtin) ||
            !await db.Categories.AnyAsync(category => category.Id == request.CategoryId, cancellationToken) ||
            (request.Gtin is not null && await db.ProductGroups.AnyAsync(item =>
                item.Id != groupId && item.Gtin == request.Gtin.Trim(), cancellationToken)))
            return null;
        if (await db.Products.AnyAsync(product => product.ProductGroupId == groupId &&
                product.CategoryId != request.CategoryId, cancellationToken))
            return null;
        group.Name = Clean(request.Name);
        group.Gtin = CleanNullable(request.Gtin);
        group.CategoryId = request.CategoryId;
        await db.SaveChangesAsync(cancellationToken);
        return await ProductGroupResponseAsync(group, cancellationToken);
    }

    public async Task<CatalogueResult> AssignProductGroupAsync(
        Guid productId, Guid? groupId, CancellationToken cancellationToken)
    {
        var product = await db.Products.SingleOrDefaultAsync(item =>
            item.Id == productId && item.Status == Approved, cancellationToken);
        if (product is null) return CatalogueResult.NotFound;
        if (groupId is { } id)
        {
            var group = await db.ProductGroups.SingleOrDefaultAsync(item => item.Id == id, cancellationToken);
            if (group is null) return CatalogueResult.NotFound;
            if (group.CategoryId != product.CategoryId ||
                (group.Gtin is not null && product.Gtin is not null && group.Gtin != product.Gtin))
                return CatalogueResult.InvalidInput;
        }
        product.ProductGroupId = groupId;
        product.UpdatedAt = DateTimeOffset.UtcNow;
        await db.SaveChangesAsync(cancellationToken);
        return CatalogueResult.Success;
    }

    public async Task<IReadOnlyList<PublicProductResponse>> ListPublicProductsAsync(
        Guid? categoryId, string? search, CancellationToken cancellationToken)
    {
        var rows = await PublicProductQuery(categoryId: categoryId, search: search)
            .Take(100).ToListAsync(cancellationToken);
        return await PublicProductResponsesAsync(rows, cancellationToken);
    }

    public async Task<PublicProductResponse?> GetPublicProductAsync(
        Guid productId, CancellationToken cancellationToken)
    {
        var row = await PublicProductQuery(productId: productId)
            .SingleOrDefaultAsync(cancellationToken);
        if (row is null) return null;
        var responses = await PublicProductResponsesAsync([row], cancellationToken);
        return responses[0];
    }

    public async Task<IReadOnlyList<ProductOfferResponse>?> ListPublicProductOffersAsync(
        Guid productId, CancellationToken cancellationToken)
    {
        var product = await PublicProductQuery(productId: productId)
            .SingleOrDefaultAsync(cancellationToken);
        if (product is null) return null;
        if (product.Product.ProductGroupId is not { } groupId) return [];

        var offers = await PublicProductQuery(productGroupId: groupId, excludingProductId: productId)
            .ToListAsync(cancellationToken);
        if (offers.Count == 0) return [];
        var productIds = offers.Select(offer => offer.Product.Id).ToArray();
        var inventory = await db.InventoryItems.AsNoTracking().Where(item =>
            productIds.Contains(item.ProductId) && item.VariantId == null).ToListAsync(cancellationToken);
        var images = await db.ProductImages.AsNoTracking().Where(image =>
                productIds.Contains(image.ProductId) && image.ScanStatus == UploadScanStatus.Clean)
            .OrderByDescending(image => image.IsPrimary).ThenBy(image => image.DisplayOrder)
            .ToListAsync(cancellationToken);
        return offers.Select(offer =>
        {
            var stock = inventory.SingleOrDefault(item =>
                item.ProductId == offer.Product.Id && item.StoreId == offer.StoreId);
            var image = images.FirstOrDefault(item => item.ProductId == offer.Product.Id);
            return new ProductOfferResponse(offer.Product.Id, offer.StoreId, offer.StoreName,
                offer.Product.Price, stock is null ? 0 : stock.PhysicalQuantity - stock.ReservedQuantity,
                image is null ? null : PublicImageUrl(offer.Product.Id, image.Id),
                offer.Product.CollectionOnly ? "Collection only" :
                    !HasParcelDetails(offer.Product) ? "Parcel details needed" : "Not yet confirmed");
        }).ToArray();
    }

    private IQueryable<PublicProductRow> PublicProductQuery(
        Guid? productId = null, Guid? categoryId = null, string? search = null,
        Guid? productGroupId = null, Guid? excludingProductId = null)
    {
        var term = string.IsNullOrWhiteSpace(search) ? null : $"%{search.Trim()}%";
        return from product in db.Products.AsNoTracking()
            join store in db.Stores.AsNoTracking() on product.StoreId equals store.Id
            join category in db.Categories.AsNoTracking() on product.CategoryId equals category.Id
            where product.Status == Approved && store.Status == Approved && category.IsActive &&
                  db.Vendors.Any(vendor => vendor.Id == store.VendorId && vendor.Status == Approved) &&
                  (!productId.HasValue || product.Id == productId.Value) &&
                  (!categoryId.HasValue || product.CategoryId == categoryId.Value) &&
                  (!productGroupId.HasValue || product.ProductGroupId == productGroupId.Value) &&
                  (!excludingProductId.HasValue || product.Id != excludingProductId.Value) &&
                  (term == null || EF.Functions.ILike(product.Name, term) ||
                   EF.Functions.ILike(product.Brand ?? string.Empty, term) ||
                   EF.Functions.ILike(product.Sku, term) ||
                   EF.Functions.ILike(product.Gtin ?? string.Empty, term))
            orderby product.Name
            select new PublicProductRow(product, store.Id, store.Name, category.Id, category.Name);
    }

    private async Task<IReadOnlyList<PublicProductResponse>> PublicProductResponsesAsync(
        List<PublicProductRow> rows, CancellationToken cancellationToken)
    {
        if (rows.Count == 0) return [];
        var productIds = rows.Select(row => row.Product.Id).ToArray();
        var images = await db.ProductImages.AsNoTracking().Where(image =>
                productIds.Contains(image.ProductId) && image.ScanStatus == UploadScanStatus.Clean)
            .OrderBy(image => image.DisplayOrder).ToListAsync(cancellationToken);
        var inventory = await db.InventoryItems.AsNoTracking().Where(item =>
            productIds.Contains(item.ProductId) && item.VariantId == null).ToListAsync(cancellationToken);
        return rows.Select(row =>
        {
            var stock = inventory.SingleOrDefault(item =>
                item.ProductId == row.Product.Id && item.StoreId == row.StoreId);
            return new PublicProductResponse(row.Product.Id, row.StoreId, row.StoreName, row.CategoryId,
                row.CategoryName, row.Product.ProductGroupId, row.Product.Name, row.Product.Slug,
                row.Product.Description, row.Product.Sku, row.Product.Gtin, row.Product.Brand,
                row.Product.Price, row.Product.CompareAtPrice, row.Product.VatCategory,
                stock is null ? 0 : stock.PhysicalQuantity - stock.ReservedQuantity,
                images.Where(image => image.ProductId == row.Product.Id)
                    .Select(image => new ProductImageResponse(image.Id,
                        PublicImageUrl(row.Product.Id, image.Id), image.DisplayOrder, image.IsPrimary, image.ScanStatus))
                    .ToArray(), row.Product.CollectionOnly, HasParcelDetails(row.Product));
        }).ToArray();
    }

    private async Task<ProductImageFile?> OpenImageAsync(
        Guid productId, Guid imageId, CancellationToken cancellationToken)
    {
        var image = await db.ProductImages.AsNoTracking().SingleOrDefaultAsync(item =>
            item.Id == imageId && item.ProductId == productId &&
            item.ScanStatus == UploadScanStatus.Clean, cancellationToken);
        if (image is null) return null;
        var content = await imageStorage.OpenReadAsync(image.StorageReference);
        return content is null ? null : new ProductImageFile(content, image.ContentType);
    }

    private async Task<VendorProductResponse> VendorProductResponseAsync(
        Product product, CancellationToken cancellationToken)
    {
        var store = await db.Stores.AsNoTracking().SingleAsync(item => item.Id == product.StoreId, cancellationToken);
        var category = await db.Categories.AsNoTracking().SingleAsync(item => item.Id == product.CategoryId, cancellationToken);
        var group = product.ProductGroupId is { } groupId
            ? await db.ProductGroups.AsNoTracking().SingleOrDefaultAsync(item => item.Id == groupId, cancellationToken)
            : null;
        var suggested = group is null ? await SuggestedGroupAsync(product, cancellationToken) : null;
        return new VendorProductResponse(product.Id, product.StoreId, store.Name, product.CategoryId, category.Name,
            product.ProductGroupId, suggested?.Id, suggested?.Name, product.Name, product.Slug,
            product.Description, product.Sku, product.Gtin, product.Brand, product.Price,
            product.CompareAtPrice, product.VatCategory, product.Status, product.ReviewReason,
            await ImageResponsesAsync(product.Id, admin: false, cancellationToken), product.CreatedAt, product.UpdatedAt,
            product.WeightKg, product.PackedLengthCm, product.PackedWidthCm, product.PackedHeightCm,
            product.CollectionOnly, HasParcelDetails(product));
    }

    private async Task<IReadOnlyList<ProductImageResponse>> ImageResponsesAsync(
        Guid productId, bool admin, CancellationToken cancellationToken)
    {
        var images = await db.ProductImages.AsNoTracking().Where(image => image.ProductId == productId)
            .OrderBy(image => image.DisplayOrder).ToListAsync(cancellationToken);
        var responses = images.Select(image => new ProductImageResponse(image.Id,
            image.ScanStatus != UploadScanStatus.Clean ? null :
                admin ? AdminImageUrl(productId, image.Id) : VendorImageUrl(productId, image.Id),
            image.DisplayOrder, image.IsPrimary, image.ScanStatus)).ToList();
        var pending = await db.PendingUploads.AsNoTracking().Where(upload => upload.TargetId == productId &&
                upload.Kind == PendingUploadQueue.Image)
            .OrderBy(upload => upload.CreatedAt).ToListAsync(cancellationToken);
        foreach (var upload in pending)
        {
            if (upload.ExpectedReference is not null)
            {
                var replaced = images.Find(image => image.StorageReference == upload.ExpectedReference);
                if (replaced is not null) responses.RemoveAll(image => image.Id == replaced.Id);
            }
            responses.Add(new ProductImageResponse(upload.Id, null, responses.Count, responses.Count == 0,
                upload.Status));
        }
        return responses;
    }

    private async Task<ProductGroup?> SuggestedGroupAsync(Product product, CancellationToken cancellationToken)
    {
        if (product.ProductGroupId is not null || product.Gtin is null) return null;
        return await db.ProductGroups.AsNoTracking().SingleOrDefaultAsync(group =>
            group.Gtin == product.Gtin && group.CategoryId == product.CategoryId, cancellationToken);
    }

    private async Task<ProductGroupResponse> ProductGroupResponseAsync(
        ProductGroup group, CancellationToken cancellationToken)
    {
        var categoryName = await db.Categories.AsNoTracking().Where(category => category.Id == group.CategoryId)
            .Select(category => category.Name).SingleAsync(cancellationToken);
        var count = await db.Products.CountAsync(product => product.ProductGroupId == group.Id, cancellationToken);
        return new ProductGroupResponse(group.Id, group.Name, group.Gtin, group.CategoryId,
            categoryName, count, group.CreatedAt);
    }

    private Task<int> LockProductAsync(Guid productId, CancellationToken cancellationToken) =>
        db.Database.ExecuteSqlInterpolatedAsync(
            $"SELECT 1 FROM catalogue.\"Products\" WHERE \"Id\" = {productId} FOR UPDATE", cancellationToken);

    private async Task<Vendor?> GetApprovedVendorAsync(Guid userId, CancellationToken cancellationToken) =>
        await db.VendorUsers.Where(member => member.UserId == userId && member.Status == "Active")
            .Select(member => member.VendorId)
            .Join(db.Vendors.Where(vendor => vendor.Status == Approved),
                vendorId => vendorId, vendor => vendor.Id, (_, vendor) => vendor)
            .SingleOrDefaultAsync(cancellationToken);

    private Task<bool> IsApprovedStoreAsync(
        Guid vendorId, Guid storeId, CancellationToken cancellationToken) =>
        db.Stores.AnyAsync(store => store.Id == storeId && store.VendorId == vendorId &&
            store.Status == Approved, cancellationToken);

    private async Task<bool> CreatesCategoryCycleAsync(
        Guid categoryId, Guid parentId, CancellationToken cancellationToken)
    {
        var visited = new HashSet<Guid>();
        Guid? current = parentId;
        while (current is { } id)
        {
            if (id == categoryId || !visited.Add(id)) return true;
            current = await db.Categories.Where(category => category.Id == id)
                .Select(category => category.ParentCategoryId).SingleOrDefaultAsync(cancellationToken);
        }
        return false;
    }

    private async Task<string> UniqueProductSlugAsync(
        string name, Guid? productId, CancellationToken cancellationToken)
    {
        var slug = Slugify(name);
        if (!await db.Products.AnyAsync(product => product.Id != productId && product.Slug == slug, cancellationToken))
            return slug;
        var suffix = Guid.NewGuid().ToString("N")[..8];
        return $"{slug}-{suffix}";
    }

    private static bool ValidProduct(ProductSaveRequest request) =>
        request.StoreId != Guid.Empty && request.CategoryId != Guid.Empty &&
        request.Name.Trim().Length is >= 3 and <= 120 &&
        request.Description.Trim().Length is >= 20 and <= 2000 &&
        request.Sku.Trim().Length is >= 1 and <= 80 &&
        request.Price > 0 && (request.CompareAtPrice is null || request.CompareAtPrice > request.Price) &&
        ValidGtin(request.Gtin) && request.VatCategory is "Standard" or "ZeroRated" or "Exempt" &&
        ValidParcelMeasurement(request.WeightKg, 30m, 3) &&
        ValidParcelMeasurement(request.PackedLengthCm, 120m, 2) &&
        ValidParcelMeasurement(request.PackedWidthCm, 120m, 2) &&
        ValidParcelMeasurement(request.PackedHeightCm, 120m, 2);

    private static bool ValidParcelMeasurement(decimal? value, decimal maximum, int decimalPlaces) =>
        value is null || value > 0 && value <= maximum && value == decimal.Round(value.Value, decimalPlaces);

    private static bool HasParcelDetails(Product product) =>
        product.WeightKg.HasValue && product.PackedLengthCm.HasValue &&
        product.PackedWidthCm.HasValue && product.PackedHeightCm.HasValue;

    private static bool ValidGtin(string? value) =>
        string.IsNullOrWhiteSpace(value) ||
        ((value.Length is 8 or 12 or 13 or 14) && value.All(char.IsAsciiDigit));

    private static string Clean(string value) => value.Trim();
    private static string? CleanNullable(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private static string Slugify(string value)
    {
        var slug = new System.Text.StringBuilder();
        var separator = false;
        foreach (var character in value.Trim().ToLowerInvariant())
        {
            if (char.IsLetterOrDigit(character))
            {
                if (separator && slug.Length > 0) slug.Append('-');
                slug.Append(character);
                separator = false;
            }
            else separator = true;
        }
        return slug.Length == 0 ? "item" : slug.ToString();
    }

    private static CategoryResponse ToResponse(Category category) =>
        new(category.Id, category.ParentCategoryId, category.Name, category.Description,
            category.Slug, category.IsActive, category.DisplayOrder);

    private static string VendorImageUrl(Guid productId, Guid imageId) =>
        $"/api/v1/vendors/me/products/{productId}/images/{imageId}";

    private static string AdminImageUrl(Guid productId, Guid imageId) =>
        $"/api/v1/admin/products/{productId}/images/{imageId}";

    private static string PublicImageUrl(Guid productId, Guid imageId) =>
        $"/api/v1/products/{productId}/images/{imageId}";

    private sealed record PublicProductRow(
        Product Product, Guid StoreId, string StoreName, Guid CategoryId, string CategoryName);
}
