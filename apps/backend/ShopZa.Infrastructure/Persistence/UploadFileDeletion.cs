namespace ShopZa.Infrastructure.Persistence;

public sealed class UploadFileDeletion
{
    public required string Area { get; set; }
    public required string StorageReference { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
}
