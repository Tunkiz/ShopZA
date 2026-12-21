using NpgsqlTypes;

namespace ShopZa.Infrastructure.Persistence;

public sealed class Product
{
    public Guid Id { get; set; }
    public Guid StoreId { get; set; }
    public Guid CategoryId { get; set; }
    public Guid? ProductGroupId { get; set; }
    public required string Name { get; set; }
    public required string Slug { get; set; }
    public required string Description { get; set; }
    public required string Sku { get; set; }
    public string? Gtin { get; set; }
    public string? Brand { get; set; }
    public decimal Price { get; set; }
    public decimal? CompareAtPrice { get; set; }
    public decimal? WeightKg { get; set; }
    public decimal? PackedLengthCm { get; set; }
    public decimal? PackedWidthCm { get; set; }
    public decimal? PackedHeightCm { get; set; }
    public bool CollectionOnly { get; set; }
    public required string VatCategory { get; set; }
    public required string Status { get; set; }
    public NpgsqlTsVector SearchVector { get; set; } = null!;
    public string? ReviewReason { get; set; }
    public Guid? ReviewedBy { get; set; }
    public DateTimeOffset? ReviewedAt { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
}
