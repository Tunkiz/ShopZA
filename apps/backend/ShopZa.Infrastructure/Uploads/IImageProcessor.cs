namespace ShopZa.Infrastructure.Uploads;

public interface IImageProcessor
{
    Task<ProcessedImage> ProcessAsync(
        Stream content,
        long maximumSizeBytes,
        CancellationToken cancellationToken,
        bool resizeForDisplay = true);
}

public sealed record ProcessedImage(
    byte[] DisplayBytes,
    byte[] ThumbnailBytes,
    string ContentType);
