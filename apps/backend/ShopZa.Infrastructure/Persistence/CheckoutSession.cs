namespace ShopZa.Infrastructure.Persistence;

public sealed class CheckoutSession
{
    public Guid Id { get; set; }
    public Guid? CustomerId { get; set; }
    public string? GuestTokenHash { get; set; }
    public Guid CartId { get; set; }
    public string CartSnapshot { get; set; } = "{}";
    public string? DeliveryAddressSnapshot { get; set; }
    public string QuoteTotals { get; set; } = "{}";
    public string? IdempotencyKey { get; set; }
    public Guid? OrderId { get; set; }
    public string Status { get; set; } = "Quoted";
    public DateTimeOffset QuoteExpiresAt { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
}
