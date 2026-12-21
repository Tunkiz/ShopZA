using ShopZa.Contracts.Catalogue;

namespace ShopZa.Application.Catalogue;

public interface ICatalogueService
{
    Task<IReadOnlyList<CategoryResponse>> ListCategoriesAsync(bool activeOnly, CancellationToken cancellationToken);
    Task<CategoryResponse?> CreateCategoryAsync(CategoryRequest request, CancellationToken cancellationToken);
    Task<CategoryResponse?> UpdateCategoryAsync(Guid categoryId, CategoryRequest request, CancellationToken cancellationToken);
    Task<IReadOnlyList<VendorProductResponse>> ListVendorProductsAsync(
        Guid userId, string? status, CancellationToken cancellationToken);
    Task<VendorProductResponse?> GetVendorProductAsync(Guid userId, Guid productId, CancellationToken cancellationToken);
    Task<VendorProductResponse?> CreateProductAsync(Guid userId, ProductSaveRequest request, CancellationToken cancellationToken);
    Task<VendorProductResponse?> UpdateProductAsync(
        Guid userId, Guid productId, ProductSaveRequest request, CancellationToken cancellationToken);
    Task<CatalogueResult> SubmitProductAsync(Guid userId, Guid productId, CancellationToken cancellationToken);
    Task<CatalogueResult> ArchiveProductAsync(Guid userId, Guid productId, CancellationToken cancellationToken);
    Task<ProductImageResponse?> UploadProductImageAsync(
        Guid userId, Guid productId, string fileName, string contentType, long sizeBytes,
        Stream content, CancellationToken cancellationToken);
    Task<ProductImageFile?> OpenVendorImageAsync(
        Guid userId, Guid productId, Guid imageId, CancellationToken cancellationToken);
    Task<ProductImageFile?> OpenAdminImageAsync(Guid productId, Guid imageId, CancellationToken cancellationToken);
    Task<ProductImageFile?> OpenPublicImageAsync(Guid productId, Guid imageId, CancellationToken cancellationToken);
    Task<IReadOnlyList<InventoryResponse>> ListInventoryAsync(Guid userId, CancellationToken cancellationToken);
    Task<CatalogueResult> UpdateInventoryAsync(
        Guid userId, Guid inventoryId, InventoryUpdateRequest request, CancellationToken cancellationToken);
    Task<IReadOnlyList<AdminProductResponse>> ListAdminProductsAsync(
        string? status, CancellationToken cancellationToken);
    Task<int> CountApprovedProductsMissingParcelDetailsAsync(CancellationToken cancellationToken);
    Task<CatalogueResult> ReviewProductAsync(
        Guid actorId, Guid productId, bool approved, string? reason, CancellationToken cancellationToken);
    Task<IReadOnlyList<ProductGroupResponse>> ListProductGroupsAsync(CancellationToken cancellationToken);
    Task<ProductGroupResponse?> CreateProductGroupAsync(ProductGroupRequest request, CancellationToken cancellationToken);
    Task<ProductGroupResponse?> UpdateProductGroupAsync(
        Guid groupId, ProductGroupRequest request, CancellationToken cancellationToken);
    Task<CatalogueResult> AssignProductGroupAsync(
        Guid productId, Guid? groupId, CancellationToken cancellationToken);
    Task<IReadOnlyList<PublicProductResponse>> ListPublicProductsAsync(
        Guid? categoryId, string? search, CancellationToken cancellationToken);
    Task<PublicProductResponse?> GetPublicProductAsync(Guid productId, CancellationToken cancellationToken);
    Task<IReadOnlyList<ProductOfferResponse>?> ListPublicProductOffersAsync(
        Guid productId, CancellationToken cancellationToken);
}
