using Microsoft.EntityFrameworkCore;
using ShopZa.Application.Catalogue;
using ShopZa.Application.Discovery;
using ShopZa.Contracts.Catalogue;
using ShopZa.Contracts.Discovery;
using ShopZa.Infrastructure.Persistence;
using ShopZa.Infrastructure.Uploads;

namespace ShopZa.Infrastructure.Discovery;

public sealed class DiscoveryService(ShopZaDbContext db, ICatalogueService catalogue) : IDiscoveryService
{
    private const string Approved = "Approved";
    private const int MaximumPageSize = 48;

    public async Task<DiscoveryProductPage> SearchProductsAsync(
        DiscoverySearchRequest request, CancellationToken cancellationToken)
    {
        var page = Math.Max(1, request.Page);
        var pageSize = Math.Clamp(request.PageSize, 1, MaximumPageSize);
        var query = PublicProducts();
        var search = Clean(request.Search);
        var pattern = search is null ? null : $"%{search}%";

        if (search is not null)
        {
            query = query.Where(row =>
                row.Product.SearchVector.Matches(EF.Functions.PlainToTsQuery("simple", search)) ||
                EF.Functions.ILike(row.Store.Name, pattern!) ||
                EF.Functions.ILike(row.Category.Name, pattern!) ||
                EF.Functions.TrigramsAreSimilar(row.Product.Name, search) ||
                EF.Functions.TrigramsAreSimilar(row.Store.Name, search));
        }

        if (request.CategoryId is { } categoryId)
            query = query.Where(row => row.Product.CategoryId == categoryId);
        if (!string.IsNullOrWhiteSpace(request.Brand))
            query = query.Where(row => EF.Functions.ILike(row.Product.Brand ?? string.Empty,
                $"%{request.Brand.Trim()}%"));
        if (request.StoreId is { } storeId)
            query = query.Where(row => row.Store.Id == storeId);
        if (!string.IsNullOrWhiteSpace(request.StoreProvince))
            query = query.Where(row => EF.Functions.ILike(row.Store.Province, request.StoreProvince.Trim()));
        if (!string.IsNullOrWhiteSpace(request.StoreCity))
            query = query.Where(row => EF.Functions.ILike(row.Store.City, request.StoreCity.Trim()));
        if (request.MinPrice is { } minPrice)
            query = query.Where(row => row.Product.Price >= minPrice);
        if (request.MaxPrice is { } maxPrice)
            query = query.Where(row => row.Product.Price <= maxPrice);
        if (request.ProductGroupId is { } groupId)
            query = query.Where(row => row.Product.ProductGroupId == groupId);
        if (request.InStockOnly)
            query = query.Where(row => db.InventoryItems.Any(item =>
                item.ProductId == row.Product.Id && item.StoreId == row.Store.Id && item.VariantId == null &&
                item.PhysicalQuantity > item.ReservedQuantity));
        if (request.DealsOnly)
            query = query.Where(row => row.Product.CompareAtPrice > row.Product.Price);
        if (request.DeliverableOnly)
        {
            if (string.IsNullOrWhiteSpace(request.DeliveryCity) ||
                string.IsNullOrWhiteSpace(request.DeliveryProvince))
                throw new ArgumentException("A city and province are required to filter delivery coverage.");
            var city = request.DeliveryCity.Trim();
            var province = request.DeliveryProvince.Trim();
            query = query.Where(row => db.StoreServiceAreas.Any(area =>
                area.StoreId == row.Store.Id && area.IsActive &&
                ((area.AreaType == "Province" && EF.Functions.ILike(area.AreaValue, province)) ||
                 (area.AreaType == "City" && EF.Functions.ILike(area.AreaValue, city)))) &&
                !row.Product.CollectionOnly && row.Product.WeightKg != null &&
                row.Product.PackedLengthCm != null && row.Product.PackedWidthCm != null &&
                row.Product.PackedHeightCm != null);
        }

        var totalCount = await query.CountAsync(cancellationToken);
        query = ApplySort(query, request.Sort, search);
        var rows = await query.Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(cancellationToken);
        var products = await ToListingProductsAsync(
            rows, request.DeliveryCity, request.DeliveryProvince, cancellationToken);
        return new DiscoveryProductPage(products, page, pageSize, totalCount);
    }

    public async Task<DiscoveryStorePage> SearchStoresAsync(
        string? search, string? city, string? province, int page, int pageSize,
        CancellationToken cancellationToken)
    {
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, MaximumPageSize);
        var stores = PublicStores();
        if (!string.IsNullOrWhiteSpace(search))
        {
            var pattern = $"%{search.Trim()}%";
            stores = stores.Where(store => EF.Functions.ILike(store.Name, pattern) ||
                EF.Functions.ILike(store.MainCategory, pattern));
        }
        if (!string.IsNullOrWhiteSpace(city))
            stores = stores.Where(store => EF.Functions.ILike(store.City, city.Trim()));
        if (!string.IsNullOrWhiteSpace(province))
            stores = stores.Where(store => EF.Functions.ILike(store.Province, province.Trim()));

        var totalCount = await stores.CountAsync(cancellationToken);
        var rows = await stores.OrderBy(store => store.Name)
            .Skip((page - 1) * pageSize).Take(pageSize)
            .Select(store => new
            {
                Store = store,
                ProductCount = db.Products.Count(product =>
                    product.StoreId == store.Id && product.Status == Approved &&
                    db.Categories.Any(category =>
                        category.Id == product.CategoryId && category.IsActive))
            }).ToListAsync(cancellationToken);
        var items = rows.Select(row => new DiscoveryStoreSummary(row.Store.Id,
            row.Store.Name, row.Store.Slug, row.Store.MainCategory, row.Store.City,
            row.Store.Province, row.Store.CollectionEnabled, row.ProductCount)).ToArray();
        return new DiscoveryStorePage(items, page, pageSize, totalCount);
    }

    public async Task<DiscoveryStoreDetail?> GetStoreAsync(
        string slug, CancellationToken cancellationToken)
    {
        var store = await PublicStores().SingleOrDefaultAsync(
            item => item.Slug == slug, cancellationToken);
        if (store is null) return null;
        var areaRows = await db.StoreServiceAreas.AsNoTracking()
            .Where(area => area.StoreId == store.Id && area.IsActive)
            .OrderBy(area => area.AreaType).ThenBy(area => area.AreaValue)
            .ToListAsync(cancellationToken);
        return new DiscoveryStoreDetail(store.Id, store.Name, store.Slug, store.Address,
            store.MainCategory, store.City, store.Province, store.CollectionEnabled,
            areaRows.Select(area => $"{area.AreaType}: {area.AreaValue}").ToArray());
    }

    public async Task<DiscoveryFilterOptions> GetFilterOptionsAsync(CancellationToken cancellationToken)
    {
        var brands = await PublicProducts().Where(row => row.Product.Brand != null)
            .Select(row => row.Product.Brand!).Distinct().OrderBy(brand => brand)
            .ToArrayAsync(cancellationToken);
        var stores = await PublicStores().Select(store => new { store.City, store.Province })
            .Distinct().ToListAsync(cancellationToken);
        return new DiscoveryFilterOptions(brands,
            stores.Select(store => store.City).Distinct(StringComparer.OrdinalIgnoreCase)
                .OrderBy(city => city).ToArray(),
            stores.Select(store => store.Province).Distinct(StringComparer.OrdinalIgnoreCase)
                .OrderBy(province => province).ToArray());
    }

    public async Task<DiscoveryHome> GetHomeAsync(
        string? deliveryCity, string? deliveryProvince, CancellationToken cancellationToken)
    {
        var categories = await catalogue.ListCategoriesAsync(true, cancellationToken);
        var popular = await SearchProductsAsync(new DiscoverySearchRequest(
            Sort: "popular", PageSize: 8, DeliveryCity: deliveryCity, DeliveryProvince: deliveryProvince),
            cancellationToken);
        var recent = await SearchProductsAsync(new DiscoverySearchRequest(
            Sort: "recent", PageSize: 8, DeliveryCity: deliveryCity, DeliveryProvince: deliveryProvince),
            cancellationToken);
        var deals = await SearchProductsAsync(new DiscoverySearchRequest(
            DealsOnly: true, Sort: "price-low-to-high", PageSize: 8,
            DeliveryCity: deliveryCity, DeliveryProvince: deliveryProvince), cancellationToken);
        var stores = await SearchStoresAsync(null, deliveryCity, deliveryProvince, 1, 6, cancellationToken);
        return new DiscoveryHome(categories, popular.Items, recent.Items, deals.Items, stores.Items);
    }

    private IQueryable<DiscoveryProductRow> PublicProducts() =>
        from product in db.Products.AsNoTracking()
        join store in PublicStores() on product.StoreId equals store.Id
        join category in db.Categories.AsNoTracking() on product.CategoryId equals category.Id
        where product.Status == Approved && category.IsActive &&
              db.Vendors.Any(vendor => vendor.Id == store.VendorId && vendor.Status == Approved)
        select new DiscoveryProductRow { Product = product, Store = store, Category = category };

    private IQueryable<Store> PublicStores() =>
        from store in db.Stores.AsNoTracking()
        where store.Status == Approved &&
              db.Vendors.Any(vendor => vendor.Id == store.VendorId && vendor.Status == Approved)
        select store;

    private IQueryable<DiscoveryProductRow> ApplySort(
        IQueryable<DiscoveryProductRow> query, string? sort, string? search)
    {
        switch (sort?.Trim().ToLowerInvariant())
        {
            case "price-low-to-high":
                return query.OrderBy(row => row.Product.Price).ThenBy(row => row.Product.Name);
            case "price-high-to-low":
                return query.OrderByDescending(row => row.Product.Price).ThenBy(row => row.Product.Name);
            case "popular":
                return query.OrderByDescending(row => row.Product.ProductGroupId.HasValue
                        ? db.Products.Count(product => product.ProductGroupId == row.Product.ProductGroupId &&
                            product.Status == Approved &&
                            db.Categories.Any(category =>
                                category.Id == product.CategoryId && category.IsActive) &&
                            PublicStores().Any(store => store.Id == product.StoreId))
                        : 1)
                    .ThenBy(row => row.Product.Name);
            case "recent":
                return query.OrderByDescending(row => row.Product.CreatedAt).ThenBy(row => row.Product.Name);
            default:
                if (!string.IsNullOrWhiteSpace(search))
                {
                    var exact = search.Trim();
                    return query.OrderByDescending(row => row.Product.Name == exact)
                        .ThenByDescending(row => row.Product.Name.StartsWith(exact))
                        .ThenBy(row => row.Product.Name);
                }
                return query.OrderBy(row => row.Product.Name);
        }
    }

    private async Task<IReadOnlyList<DiscoveryListingProduct>> ToListingProductsAsync(
        IReadOnlyList<DiscoveryProductRow> rows, string? deliveryCity, string? deliveryProvince,
        CancellationToken cancellationToken)
    {
        if (rows.Count == 0) return [];
        var productIds = rows.Select(row => row.Product.Id).ToArray();
        var storeIds = rows.Select(row => row.Store.Id).Distinct().ToArray();
        var images = await db.ProductImages.AsNoTracking()
            .Where(image => productIds.Contains(image.ProductId) && image.ScanStatus == UploadScanStatus.Clean)
            .OrderBy(image => image.DisplayOrder).ToListAsync(cancellationToken);
        var inventory = await db.InventoryItems.AsNoTracking().Where(item =>
            productIds.Contains(item.ProductId) && storeIds.Contains(item.StoreId) && item.VariantId == null)
            .ToListAsync(cancellationToken);
        var serviceAreas = await db.StoreServiceAreas.AsNoTracking()
            .Where(area => storeIds.Contains(area.StoreId) && area.IsActive)
            .ToListAsync(cancellationToken);
        var groupIds = rows.Where(row => row.Product.ProductGroupId.HasValue)
            .Select(row => row.Product.ProductGroupId!.Value).Distinct().ToArray();
        var offers = groupIds.Length == 0
            ? new Dictionary<Guid, int>()
            : await (from product in db.Products.AsNoTracking()
                join store in PublicStores() on product.StoreId equals store.Id
                where product.ProductGroupId.HasValue && groupIds.Contains(product.ProductGroupId.Value) &&
                      product.Status == Approved
                group product by product.ProductGroupId!.Value into grouped
                select new { GroupId = grouped.Key, Count = grouped.Count() })
                .ToDictionaryAsync(row => row.GroupId, row => row.Count, cancellationToken);

        return rows.Select(row =>
        {
            var stock = inventory.SingleOrDefault(item =>
                item.ProductId == row.Product.Id && item.StoreId == row.Store.Id);
            var productImages = images.Where(image => image.ProductId == row.Product.Id)
                .Select(image => new ProductImageResponse(image.Id,
                    $"/api/v1/products/{row.Product.Id}/images/{image.Id}",
                    image.DisplayOrder, image.IsPrimary, image.ScanStatus)).ToArray();
            var areas = serviceAreas.Where(area => area.StoreId == row.Store.Id).ToArray();
            var delivery = row.Product.CollectionOnly ? "Collection only" :
                row.Product.WeightKg is null || row.Product.PackedLengthCm is null ||
                row.Product.PackedWidthCm is null || row.Product.PackedHeightCm is null
                    ? "Parcel details needed"
                    : ResolveDeliveryAvailability(areas, deliveryCity, deliveryProvince);
            var offerCount = row.Product.ProductGroupId is { } id && offers.TryGetValue(id, out var count)
                ? count
                : 1;
            return new DiscoveryListingProduct(row.Product.Id, row.Store.Id, row.Store.Name,
                row.Store.Slug, row.Store.City, row.Store.Province, row.Store.CollectionEnabled,
                row.Category.Id, row.Category.Name, row.Product.ProductGroupId, offerCount,
                row.Product.Name, row.Product.Slug, row.Product.Description, row.Product.Sku,
                row.Product.Brand, row.Product.Price, row.Product.CompareAtPrice,
                stock is null ? 0 : stock.PhysicalQuantity - stock.ReservedQuantity,
                delivery, productImages, row.Product.CollectionOnly,
                row.Product.WeightKg.HasValue && row.Product.PackedLengthCm.HasValue &&
                row.Product.PackedWidthCm.HasValue && row.Product.PackedHeightCm.HasValue);
        }).ToArray();
    }

    private static string ResolveDeliveryAvailability(
        IReadOnlyList<StoreServiceArea> areas, string? city, string? province)
    {
        if (string.IsNullOrWhiteSpace(city) || string.IsNullOrWhiteSpace(province))
            return "Not selected";
        if (areas.Any(area => area.AreaType == "Province" &&
                string.Equals(area.AreaValue, province.Trim(), StringComparison.OrdinalIgnoreCase)) ||
            areas.Any(area => area.AreaType == "City" &&
                string.Equals(area.AreaValue, city.Trim(), StringComparison.OrdinalIgnoreCase)))
            return "Available";
        return areas.Count == 0 || areas.Any(area => area.AreaType is "PostalCode" or "RadiusKm")
            || areas.Any(area => area.AreaType == "Suburb")
            ? "Not confirmed"
            : "Unavailable";
    }

    private static string? Clean(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private sealed class DiscoveryProductRow
    {
        public required Product Product { get; init; }
        public required Store Store { get; init; }
        public required Category Category { get; init; }
    }
}
