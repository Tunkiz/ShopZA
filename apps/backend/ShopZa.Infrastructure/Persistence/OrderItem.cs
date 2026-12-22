namespace ShopZa.Infrastructure.Persistence;

public sealed class OrderItem
{
    public Guid Id { get; set; }
    public Guid VendorOrderId { get; set; }
    public Guid ProductId { get; set; }
    public required string ProductNameSnapshot { get; set; }
    public string? SkuSnapshot { get; set; }
    public decimal UnitPrice { get; set; }
    public int Quantity { get; set; }
    public decimal LineTotal { get; set; }
    public decimal VatRate { get; set; }
    public decimal VatAmount { get; set; }
    public string? VariantSnapshot { get; set; }
}
