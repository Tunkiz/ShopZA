namespace ShopZa.Infrastructure.Persistence;

public sealed class VendorUser
{
    public Guid Id { get; set; }
    public Guid VendorId { get; set; }
    public Guid UserId { get; set; }
    public required string Role { get; set; }
    public required string Status { get; set; }
}
