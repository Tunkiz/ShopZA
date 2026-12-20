namespace ShopZa.Infrastructure.Persistence;

public sealed class StockMovement
{
    public Guid Id { get; set; }
    public Guid InventoryItemId { get; set; }
    public required string MovementType { get; set; }
    public int Quantity { get; set; }
    public required string Reference { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public Guid CreatedBy { get; set; }
}
