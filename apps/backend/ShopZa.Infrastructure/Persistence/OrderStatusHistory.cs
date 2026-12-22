namespace ShopZa.Infrastructure.Persistence;

public sealed class OrderStatusHistory
{
    public Guid Id { get; set; }
    public Guid? OrderId { get; set; }
    public Guid? VendorOrderId { get; set; }
    public string? PreviousStatus { get; set; }
    public required string NewStatus { get; set; }
    public Guid? ChangedBy { get; set; }
    public string? Reason { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
}
