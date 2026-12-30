using ShopZa.Infrastructure.Uploads;

namespace ShopZa.Infrastructure.Persistence;

public sealed class VendorDocument
{
    public Guid Id { get; set; }
    public Guid VendorId { get; set; }
    public required string DocumentType { get; set; }
    public required string StorageReference { get; set; }
    public required string FileName { get; set; }
    public required string ContentType { get; set; }
    public string ScanStatus { get; set; } = UploadScanStatus.Pending;
    public long SizeBytes { get; set; }
    public required string VerificationStatus { get; set; }
    public DateTimeOffset SubmittedAt { get; set; }
    public Guid? ReviewedBy { get; set; }
    public DateTimeOffset? ReviewedAt { get; set; }
    public string? ReviewNote { get; set; }
}
