namespace ShopZa.Infrastructure.Persistence;

public sealed class VendorRoleRequest
{
    public Guid UserId { get; set; }
    public required string Status { get; set; }
    public DateTimeOffset RequestedAt { get; set; }
}
