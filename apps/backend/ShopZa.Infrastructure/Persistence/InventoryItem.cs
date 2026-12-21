namespace ShopZa.Infrastructure.Persistence;

public sealed class InventoryItem
{
    public Guid Id { get; set; }
    public Guid ProductId { get; set; }
    public Guid StoreId { get; set; }
    public Guid? VariantId { get; set; }
    public int PhysicalQuantity { get; set; }
    public int ReservedQuantity { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
}
