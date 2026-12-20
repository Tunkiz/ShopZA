namespace ShopZa.Infrastructure.Persistence;

public sealed class ProductVariant
{
    public Guid Id { get; set; }
    public Guid ProductId { get; set; }
    public required string Sku { get; set; }
    public required string Name { get; set; }
    public string Attributes { get; set; } = "{}";
    public decimal? PriceOverride { get; set; }
    public bool IsActive { get; set; }
}
