namespace ShopZa.Infrastructure.Uploads;

public sealed class QuarantineStorage(IFileStore files)
{
    public async Task<string> SaveAsync(Stream content, CancellationToken cancellationToken)
    {
        await using var buffer = await PendingUploadQueue.BufferAsync(content, cancellationToken);
        return await files.SaveAsync(UploadStorageArea.Quarantine, buffer, null, cancellationToken);
    }

    public Stream OpenRead(string reference) => files.OpenRead(UploadStorageArea.Quarantine, reference);

    public void Delete(string reference) => files.Delete(UploadStorageArea.Quarantine, reference);

    public IEnumerable<string> FindOlderThan(DateTimeOffset cutoff) =>
        files.FindOlderThan(UploadStorageArea.Quarantine, cutoff);
}
