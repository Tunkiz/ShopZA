namespace ShopZa.Infrastructure.Persistence;

public sealed class StockReservation
{
    public Guid Id { get; set; }
    public Guid InventoryItemId { get; set; }
    public Guid CheckoutSessionId { get; set; }
    public Guid? OrderId { get; set; }
    public int Quantity { get; set; }
    public string Status { get; set; } = "Active";
    public DateTimeOffset ExpiresAt { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
}
