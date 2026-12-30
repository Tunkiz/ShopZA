namespace ShopZa.Infrastructure.Uploads;

public sealed class UploadContentProcessor(IUploadScanner scanner, IImageProcessor imageProcessor)
{
    private const int MaximumSizeBytes = 5 * 1024 * 1024;

    public async Task<ProcessedUpload> ProcessAsync(
        Stream content, UploadStorageArea area, CancellationToken cancellationToken)
    {
        if (area is not (UploadStorageArea.ProductImages or UploadStorageArea.VendorDocuments))
            throw new ArgumentOutOfRangeException(nameof(area));
        await using var buffer = await PendingUploadQueue.BufferAsync(content, cancellationToken);
        var detectedType = UploadContentTypes.Detect(buffer.GetBuffer().AsSpan(0, checked((int)buffer.Length)));
        var accepted = area == UploadStorageArea.ProductImages
            ? detectedType is "image/jpeg" or "image/png" or "image/webp"
            : detectedType is "application/pdf" or "image/jpeg" or "image/png";
        if (!accepted) throw new InvalidDataException("The upload type is not accepted.");

        buffer.Position = 0;
        await scanner.ScanAsync(buffer, cancellationToken);
        if (detectedType == "application/pdf")
            return new ProcessedUpload(buffer.ToArray(), null, detectedType);

        buffer.Position = 0;
        var image = await imageProcessor.ProcessAsync(buffer, MaximumSizeBytes, cancellationToken,
            resizeForDisplay: area == UploadStorageArea.ProductImages);
        return new ProcessedUpload(image.DisplayBytes,
            area == UploadStorageArea.ProductImages ? image.ThumbnailBytes : null, image.ContentType);
    }
}

public sealed record ProcessedUpload(byte[] Bytes, byte[]? Thumbnail, string ContentType);
