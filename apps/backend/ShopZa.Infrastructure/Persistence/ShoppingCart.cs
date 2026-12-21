namespace ShopZa.Infrastructure.Persistence;

public sealed class Cart
{
    public Guid Id { get; set; }
    public Guid? CustomerId { get; set; }
    public string? GuestTokenHash { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
    public ICollection<CartItem> Items { get; set; } = [];
}

public sealed class CartItem
{
    public Guid Id { get; set; }
    public Guid CartId { get; set; }
    public Guid ProductId { get; set; }
    public Guid StoreId { get; set; }
    public Guid? VariantId { get; set; }
    public int Quantity { get; set; }
    public DateTimeOffset AddedAt { get; set; }
    public Cart Cart { get; set; } = null!;
}
