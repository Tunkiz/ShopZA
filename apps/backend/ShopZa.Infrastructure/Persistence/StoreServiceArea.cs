namespace ShopZa.Infrastructure.Persistence;

public sealed class StoreServiceArea
{
    public Guid Id { get; set; }
    public Guid StoreId { get; set; }
    public required string AreaType { get; set; }
    public required string AreaValue { get; set; }
    public decimal? DeliveryFeeOverride { get; set; }
    public bool IsActive { get; set; }
}
