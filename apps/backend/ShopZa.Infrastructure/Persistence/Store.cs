namespace ShopZa.Infrastructure.Persistence;

public sealed class Store
{
    public Guid Id { get; set; }
    public Guid VendorId { get; set; }
    public required string Name { get; set; }
    public required string Slug { get; set; }
    public required string Address { get; set; }
    public required string City { get; set; }
    public required string Province { get; set; }
    public string? PostalCode { get; set; }
    public required string PhoneNumber { get; set; }
    public required string MainCategory { get; set; }
    public bool CollectionEnabled { get; set; }
    public string OperatingHours { get; set; } = "{}";
    public required string Status { get; set; }
    public Guid? ReviewedBy { get; set; }
    public DateTimeOffset? ReviewedAt { get; set; }
    public string? ReviewReason { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
}
