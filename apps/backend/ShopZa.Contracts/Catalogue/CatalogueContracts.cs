using System.ComponentModel.DataAnnotations;

namespace ShopZa.Contracts.Catalogue;

public sealed record CategoryRequest(
    [Required, StringLength(100, MinimumLength = 2)] string Name,
    [MaxLength(1000)] string? Description,
    Guid? ParentCategoryId,
    bool IsActive,
    [Range(0, 100000)] int DisplayOrder);

public sealed record CategoryResponse(
    Guid Id, Guid? ParentCategoryId, string Name, string? Description,
    string Slug, bool IsActive, int DisplayOrder);

public sealed record ProductSaveRequest(
    [Required] Guid StoreId,
    [Required] Guid CategoryId,
    [Required, StringLength(120, MinimumLength = 3)] string Name,
    [Required, StringLength(2000, MinimumLength = 20)] string Description,
    [Required, StringLength(80, MinimumLength = 1)] string Sku,
    [StringLength(14)] string? Gtin,
    [StringLength(100)] string? Brand,
    [Range(typeof(decimal), "0.01", "9999999999.99")] decimal Price,
    [Range(typeof(decimal), "0.01", "9999999999.99")] decimal? CompareAtPrice,
    [Required, RegularExpression("^(Standard|ZeroRated|Exempt)$")] string VatCategory,
    [Range(typeof(decimal), "0.001", "30")] decimal? WeightKg = null,
    [Range(typeof(decimal), "0.01", "120")] decimal? PackedLengthCm = null,
    [Range(typeof(decimal), "0.01", "120")] decimal? PackedWidthCm = null,
    [Range(typeof(decimal), "0.01", "120")] decimal? PackedHeightCm = null,
    bool CollectionOnly = false);

public sealed record ProductImageResponse(Guid Id, string? Url, int DisplayOrder, bool IsPrimary, string ScanStatus);

public sealed record VendorProductResponse(
    Guid Id, Guid StoreId, string StoreName, Guid CategoryId, string CategoryName,
    Guid? ProductGroupId, Guid? SuggestedProductGroupId, string? SuggestedProductGroupName,
    string Name, string Slug, string Description, string Sku, string? Gtin, string? Brand,
    decimal Price, decimal? CompareAtPrice, string VatCategory, string Status, string? ReviewReason,
    IReadOnlyList<ProductImageResponse> Images, DateTimeOffset CreatedAt, DateTimeOffset UpdatedAt,
    decimal? WeightKg, decimal? PackedLengthCm, decimal? PackedWidthCm, decimal? PackedHeightCm,
    bool CollectionOnly, bool HasParcelDetails);

public sealed record AdminProductResponse(
    Guid Id, Guid StoreId, string StoreName, string VendorName, Guid CategoryId, string CategoryName,
    Guid? ProductGroupId, Guid? SuggestedProductGroupId, string? SuggestedProductGroupName,
    string Name, string Sku, string? Gtin, decimal Price, string Status, string? ReviewReason,
    IReadOnlyList<ProductImageResponse> Images, DateTimeOffset UpdatedAt,
    decimal? WeightKg, decimal? PackedLengthCm, decimal? PackedWidthCm, decimal? PackedHeightCm,
    bool CollectionOnly, bool HasParcelDetails);

public sealed record PublicProductResponse(
    Guid Id, Guid StoreId, string StoreName, Guid CategoryId, string CategoryName,
    Guid? ProductGroupId, string Name, string Slug, string Description, string Sku,
    string? Gtin, string? Brand, decimal Price, decimal? CompareAtPrice, string VatCategory,
    int AvailableQuantity, IReadOnlyList<ProductImageResponse> Images,
    bool CollectionOnly, bool HasParcelDetails);

public sealed record ProductOfferResponse(
    Guid ProductId, Guid StoreId, string StoreName, decimal Price,
    int AvailableQuantity, string? ImageUrl, string DeliveryAvailability);

public sealed record InventoryResponse(
    Guid Id, Guid ProductId, Guid StoreId, string StoreName, string ProductName,
    string? Gtin, decimal Price, int PhysicalQuantity, int ReservedQuantity, int AvailableQuantity,
    string ProductStatus, DateTimeOffset UpdatedAt);

public sealed record InventoryUpdateRequest(
    [Range(0, int.MaxValue)] int PhysicalQuantity,
    [Range(typeof(decimal), "0.01", "9999999999.99")] decimal Price,
    [MaxLength(500)] string? Reason);

public sealed record ProductGroupRequest(
    [Required, StringLength(160, MinimumLength = 2)] string Name,
    [StringLength(14)] string? Gtin,
    [Required] Guid CategoryId);

public sealed record ProductGroupResponse(
    Guid Id, string Name, string? Gtin, Guid CategoryId, string CategoryName,
    int ProductCount, DateTimeOffset CreatedAt);

public sealed record ProductGroupAssignmentRequest(Guid? ProductGroupId);

public sealed record ProductReviewRequest(
    bool Approved, [MaxLength(1000)] string? Reason);

public sealed record ProductImageFile(Stream Content, string ContentType);

public enum CatalogueResult
{
    Success,
    NotFound,
    Forbidden,
    InvalidState,
    InvalidInput,
    Duplicate,
    ImagesIncomplete,
    ParcelDetailsIncomplete,
    InvalidReason
}
