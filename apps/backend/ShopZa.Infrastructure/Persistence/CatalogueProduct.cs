namespace ShopZa.Infrastructure.Persistence;

public sealed class CatalogueProduct
{
    public Guid Id { get; set; }
    public Guid StoreId { get; set; }
    public string? CategoryId { get; set; }
    public string Sku { get; set; } = "";
    public string Name { get; set; } = "";
    public decimal UnitPrice { get; set; }
    public decimal VatRate { get; set; }
    public decimal? WeightKg { get; set; }
    public decimal? LengthCm { get; set; }
    public decimal? WidthCm { get; set; }
    public decimal? HeightCm { get; set; }
    public bool CollectionOnly { get; set; }
    public bool IsApproved { get; set; }
    public bool IsActive { get; set; }
}
