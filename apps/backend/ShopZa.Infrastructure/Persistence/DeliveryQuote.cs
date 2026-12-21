namespace ShopZa.Infrastructure.Persistence;

public sealed class DeliveryQuote
{
    public Guid Id { get; set; }
    public Guid CheckoutSessionId { get; set; }
    public Guid StoreId { get; set; }
    public string ProviderCode { get; set; } = "stub";
    public decimal? Amount { get; set; }
    public string Currency { get; set; } = "ZAR";
    public string Status { get; set; } = "Unavailable";
    public string? UnavailableReason { get; set; }
    public string? ProviderQuoteReference { get; set; }
    public DateTimeOffset ExpiresAt { get; set; }
}
