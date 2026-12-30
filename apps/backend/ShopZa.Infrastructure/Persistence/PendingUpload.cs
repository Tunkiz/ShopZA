namespace ShopZa.Infrastructure.Persistence;

public sealed class PendingUpload
{
    public Guid Id { get; set; }
    public Guid UserId { get; set; }
    public Guid TargetId { get; set; }
    public required string Kind { get; set; }
    public required string FileName { get; set; }
    public required string ContentType { get; set; }
    public required string StorageReference { get; set; }
    public string? DocumentType { get; set; }
    public string? ExpectedReference { get; set; }
    public required string Status { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
}
