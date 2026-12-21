using ShopZa.Contracts.Discovery;

namespace ShopZa.Application.Discovery;

public interface IDiscoveryService
{
    Task<DiscoveryProductPage> SearchProductsAsync(
        DiscoverySearchRequest request, CancellationToken cancellationToken);
    Task<DiscoveryStorePage> SearchStoresAsync(
        string? search, string? city, string? province, int page, int pageSize,
        CancellationToken cancellationToken);
    Task<DiscoveryStoreDetail?> GetStoreAsync(string slug, CancellationToken cancellationToken);
    Task<DiscoveryFilterOptions> GetFilterOptionsAsync(CancellationToken cancellationToken);
    Task<DiscoveryHome> GetHomeAsync(
        string? deliveryCity, string? deliveryProvince, CancellationToken cancellationToken);
}
