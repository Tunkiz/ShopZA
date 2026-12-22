namespace ShopZa.Infrastructure.Persistence;

public sealed class VendorOrder
{
    public Guid Id { get; set; }
    public Guid OrderId { get; set; }
    public Guid VendorId { get; set; }
    public Guid StoreId { get; set; }
    public required string VendorOrderNumber { get; set; }
    public decimal Subtotal { get; set; }
    public decimal DeliveryFee { get; set; }
    public decimal? CommissionAmount { get; set; }
    public decimal? VendorPayableAmount { get; set; }
    public string DeliveryMethod { get; set; } = "Courier";
    public DateTimeOffset? AcceptanceDeadline { get; set; }
    public string Status { get; set; } = "PendingPayment";
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
}
