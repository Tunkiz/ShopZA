namespace ShopZa.Infrastructure.Persistence;

public sealed class ProductGroup
{
    public Guid Id { get; set; }
    public required string Name { get; set; }
    public string? Gtin { get; set; }
    public Guid CategoryId { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
}
