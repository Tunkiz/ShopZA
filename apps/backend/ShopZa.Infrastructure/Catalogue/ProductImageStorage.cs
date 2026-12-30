using ShopZa.Infrastructure.Uploads;

namespace ShopZa.Infrastructure.Catalogue;

public sealed class ProductImageStorage(IFileStore files, UploadContentProcessor processor)
{
    public async Task<(string Reference, long SizeBytes, string ContentType)> SaveAsync(
        Stream content, string contentType, CancellationToken cancellationToken)
    {
        var processed = await PrepareAsync(content, cancellationToken);
        return await StoreAsync(processed, cancellationToken);
    }

    public Task<ProcessedUpload> PrepareAsync(Stream content, CancellationToken cancellationToken) =>
        processor.ProcessAsync(content, UploadStorageArea.ProductImages, cancellationToken);

    public async Task<(string Reference, long SizeBytes, string ContentType)> StoreAsync(
        ProcessedUpload processed, CancellationToken cancellationToken)
    {
        await using var display = new MemoryStream(processed.Bytes, writable: false);
        var thumbnailBytes = processed.Thumbnail ??
            throw new InvalidOperationException("The product image processor did not produce a thumbnail.");
        await using var thumbnail = new MemoryStream(thumbnailBytes, writable: false);
        var reference = await files.SaveAsync(UploadStorageArea.ProductImages, display, thumbnail, cancellationToken);
        return (reference, processed.Bytes.Length, processed.ContentType);
    }

    public Task<Stream?> OpenReadAsync(string reference)
    {
        try
        {
            return Task.FromResult<Stream?>(files.OpenRead(UploadStorageArea.ProductImages, reference));
        }
        catch (Exception exception) when (exception is FileNotFoundException or DirectoryNotFoundException)
        {
            return Task.FromResult<Stream?>(null);
        }
    }

    public Task DeleteAsync(string reference)
    {
        files.Delete(UploadStorageArea.ProductImages, reference);
        return Task.CompletedTask;
    }
}
