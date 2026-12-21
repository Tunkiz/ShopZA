using ShopZa.Application.Shopping;

namespace ShopZa.Infrastructure.Shopping;

public sealed class StubDeliveryQuoteProvider : IDeliveryQuoteProvider
{
    public Task<DeliveryQuoteProviderResult> GetQuoteAsync(
        Guid storeId, string city, string province, CancellationToken cancellationToken) =>
        Task.FromResult(new DeliveryQuoteProviderResult(
            "stub", null, null, "A delivery price is not available yet."));
}
