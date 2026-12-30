namespace ShopZa.Infrastructure.Uploads;

public enum UploadStorageArea
{
    ProductImages,
    VendorDocuments,
    Quarantine
}

public interface IFileStore
{
    Task<string> SaveAsync(UploadStorageArea area, Stream content, Stream? thumbnail, CancellationToken cancellationToken);
    Stream OpenRead(UploadStorageArea area, string reference);
    void Delete(UploadStorageArea area, string reference);
    IEnumerable<string> FindOlderThan(UploadStorageArea area, DateTimeOffset cutoff);
}
