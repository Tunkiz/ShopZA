namespace ShopZa.Infrastructure.Persistence;

public sealed class Store
{
    public Guid Id { get; set; }
    public string Name { get; set; } = "";
    public bool IsActive { get; set; }
    public bool CollectionAvailable { get; set; }
}
