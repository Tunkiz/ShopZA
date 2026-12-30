using ShopZa.Infrastructure.Uploads;

namespace ShopZa.Infrastructure.Persistence;

public sealed class ProductImage
{
    public Guid Id { get; set; }
    public Guid ProductId { get; set; }
    public required string StorageReference { get; set; }
    public required string ContentType { get; set; }
    public string ScanStatus { get; set; } = UploadScanStatus.Pending;
    public int DisplayOrder { get; set; }
    public bool IsPrimary { get; set; }
}
