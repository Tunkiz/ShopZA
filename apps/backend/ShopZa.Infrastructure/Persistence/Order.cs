namespace ShopZa.Infrastructure.Persistence;

public sealed class Order
{
    public Guid Id { get; set; }
    public Guid CheckoutSessionId { get; set; }
    public required string OrderNumber { get; set; }
    public Guid CustomerId { get; set; }
    public string? DeliveryAddressSnapshot { get; set; }
    public decimal Subtotal { get; set; }
    public decimal DeliveryTotal { get; set; }
    public decimal DiscountTotal { get; set; }
    public decimal VatTotal { get; set; }
    public decimal GrandTotal { get; set; }
    public string Currency { get; set; } = "ZAR";
    public string PaymentStatus { get; set; } = "Pending";
    public string OrderStatus { get; set; } = "PendingPayment";
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
}
