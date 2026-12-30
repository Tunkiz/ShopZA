namespace ShopZa.Infrastructure.Persistence;

public sealed class UploadRateLimit
{
    public Guid UserId { get; set; }
    public DateTimeOffset WindowStart { get; set; }
    public int Attempts { get; set; }
}
