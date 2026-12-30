using ShopZa.Infrastructure.Uploads;

namespace ShopZa.Infrastructure.Vendors;

public sealed class VendorDocumentStorage(IFileStore files, UploadContentProcessor processor)
{
    public async Task<StoredVendorDocument> SaveAsync(
        Stream content, string contentType, CancellationToken cancellationToken)
    {
        var processed = await PrepareAsync(content, cancellationToken);
        return await StoreAsync(processed, cancellationToken);
    }

    public Task<ProcessedUpload> PrepareAsync(Stream content, CancellationToken cancellationToken) =>
        processor.ProcessAsync(content, UploadStorageArea.VendorDocuments, cancellationToken);

    public async Task<StoredVendorDocument> StoreAsync(ProcessedUpload processed, CancellationToken cancellationToken)
    {
        await using var display = new MemoryStream(processed.Bytes, writable: false);
        var reference = await files.SaveAsync(UploadStorageArea.VendorDocuments, display, null, cancellationToken);
        return new StoredVendorDocument(reference, processed.Bytes.Length, processed.ContentType);
    }

    public sealed record StoredVendorDocument(string Reference, long SizeBytes, string ContentType);

    public Task<Stream> OpenReadAsync(string reference) =>
        Task.FromResult(files.OpenRead(UploadStorageArea.VendorDocuments, reference));

    public Task DeleteAsync(string reference)
    {
        files.Delete(UploadStorageArea.VendorDocuments, reference);
        return Task.CompletedTask;
    }
}
