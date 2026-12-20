using System.ComponentModel.DataAnnotations;
using ShopZa.Contracts.Catalogue;

namespace ShopZa.Contracts.Discovery;

public sealed record DiscoverySearchRequest(
    [StringLength(100)]
    string? Search = null,
    Guid? CategoryId = null,
    [StringLength(100)]
    string? Brand = null,
    Guid? StoreId = null,
    [StringLength(100)]
    string? StoreProvince = null,
    [StringLength(100)]
    string? StoreCity = null,
    [Range(typeof(decimal), "0", "9999999999.99")]
    decimal? MinPrice = null,
    [Range(typeof(decimal), "0", "9999999999.99")]
    decimal? MaxPrice = null,
    bool InStockOnly = false,
    bool DeliverableOnly = false,
    [StringLength(100)]
    string? DeliveryCity = null,
    [StringLength(100)]
    string? DeliveryProvince = null,
    Guid? ProductGroupId = null,
    bool DealsOnly = false,
    string? Sort = "relevance",
    [Range(1, 100000)] int Page = 1,
    [Range(1, 48)] int PageSize = 24);

public sealed record DiscoveryListingProduct(
    Guid Id,
    Guid StoreId,
    string StoreName,
    string StoreSlug,
    string StoreCity,
    string StoreProvince,
    bool CollectionEnabled,
    Guid CategoryId,
    string CategoryName,
    Guid? ProductGroupId,
    int OfferCount,
    string Name,
    string Slug,
    string Description,
    string Sku,
    string? Brand,
    decimal Price,
    decimal? CompareAtPrice,
    int AvailableQuantity,
    string DeliveryAvailability,
    IReadOnlyList<ProductImageResponse> Images);

public sealed record DiscoveryProductPage(
    IReadOnlyList<DiscoveryListingProduct> Items,
    int Page,
    int PageSize,
    int TotalCount);

public sealed record DiscoveryStoreSummary(
    Guid Id,
    string Name,
    string Slug,
    string MainCategory,
    string City,
    string Province,
    bool CollectionEnabled,
    int ProductCount);

public sealed record DiscoveryStorePage(
    IReadOnlyList<DiscoveryStoreSummary> Items,
    int Page,
    int PageSize,
    int TotalCount);

public sealed record DiscoveryStoreDetail(
    Guid Id,
    string Name,
    string Slug,
    string Address,
    string MainCategory,
    string City,
    string Province,
    bool CollectionEnabled,
    IReadOnlyList<string> ServiceAreas);

public sealed record DiscoveryFilterOptions(
    IReadOnlyList<string> Brands,
    IReadOnlyList<string> Cities,
    IReadOnlyList<string> Provinces);

public sealed record DiscoveryHome(
    IReadOnlyList<CategoryResponse> Categories,
    IReadOnlyList<DiscoveryListingProduct> PopularProducts,
    IReadOnlyList<DiscoveryListingProduct> RecentProducts,
    IReadOnlyList<DiscoveryListingProduct> Deals,
    IReadOnlyList<DiscoveryStoreSummary> Stores);
