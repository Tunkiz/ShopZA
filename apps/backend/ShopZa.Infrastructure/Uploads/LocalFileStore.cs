using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;

namespace ShopZa.Infrastructure.Uploads;

public sealed class LocalFileStore : IFileStore
{
    private readonly Dictionary<UploadStorageArea, string> roots;

    public LocalFileStore(IHostEnvironment environment, IConfiguration configuration)
    {
        string Root(string key, string fallback)
        {
            var configured = configuration[key];
            var path = string.IsNullOrWhiteSpace(configured)
                ? Path.Combine(environment.ContentRootPath, "App_Data", fallback)
                : Path.IsPathRooted(configured) ? configured : Path.Combine(environment.ContentRootPath, configured);
            var root = Path.TrimEndingDirectorySeparator(Path.GetFullPath(path));
            var webRoot = Path.GetFullPath(Path.Combine(environment.ContentRootPath, "wwwroot"));
            var relative = Path.GetRelativePath(webRoot, root);
            if (relative == "." || (!Path.IsPathRooted(relative) && relative != ".." &&
                !relative.StartsWith($"..{Path.DirectorySeparatorChar}", StringComparison.Ordinal)))
                throw new InvalidOperationException("Upload storage must be outside the public web root.");
            return root;
        }

        roots = new Dictionary<UploadStorageArea, string>
        {
            [UploadStorageArea.ProductImages] = Root("ProductImages:StoragePath", "product-images"),
            [UploadStorageArea.VendorDocuments] = Root("VendorDocuments:StoragePath", "vendor-documents"),
            [UploadStorageArea.Quarantine] = Root("Uploads:QuarantinePath", "quarantine")
        };
        var comparer = OperatingSystem.IsWindows() ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal;
        if (roots.Values.Distinct(comparer).Count() != roots.Count)
            throw new InvalidOperationException("Upload storage areas must use separate directories.");
    }

    public async Task<string> SaveAsync(
        UploadStorageArea area, Stream content, Stream? thumbnail, CancellationToken cancellationToken)
    {
        if (thumbnail is not null && area != UploadStorageArea.ProductImages)
            throw new ArgumentException("Only product images can have thumbnails.", nameof(thumbnail));
        Directory.CreateDirectory(roots[area]);
        var reference = Guid.NewGuid().ToString("N");
        var path = PathFor(area, reference);
        var created = false;
        var thumbnailCreated = false;
        try
        {
            await using (var output = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.None,
                81920, FileOptions.Asynchronous | FileOptions.SequentialScan))
            {
                created = true;
                await content.CopyToAsync(output, cancellationToken);
            }
            if (thumbnail is not null)
            {
                await using var output = new FileStream(path + ".thumb", FileMode.CreateNew, FileAccess.Write,
                    FileShare.None, 81920, FileOptions.Asynchronous | FileOptions.SequentialScan);
                thumbnailCreated = true;
                await thumbnail.CopyToAsync(output, cancellationToken);
            }
            return reference;
        }
        catch
        {
            if (created) File.Delete(path);
            if (thumbnailCreated) File.Delete(path + ".thumb");
            throw;
        }
    }

    public Stream OpenRead(UploadStorageArea area, string reference) =>
        new FileStream(PathFor(area, reference), FileMode.Open, FileAccess.Read, FileShare.Read,
            81920, FileOptions.Asynchronous | FileOptions.SequentialScan);

    public void Delete(UploadStorageArea area, string reference)
    {
        var path = PathFor(area, reference);
        try
        {
            File.Delete(path);
            if (area == UploadStorageArea.ProductImages) File.Delete(path + ".thumb");
        }
        catch (DirectoryNotFoundException)
        {
        }
    }

    public IEnumerable<string> FindOlderThan(UploadStorageArea area, DateTimeOffset cutoff)
    {
        if (!Directory.Exists(roots[area])) yield break;
        foreach (var path in Directory.EnumerateFiles(roots[area]))
        {
            var reference = Path.GetFileName(path);
            if (area == UploadStorageArea.ProductImages && reference.EndsWith(".thumb", StringComparison.Ordinal))
            {
                reference = reference[..^6];
                if (File.Exists(Path.Combine(roots[area], reference))) continue;
            }
            if (Guid.TryParseExact(reference, "N", out _) &&
                File.GetLastWriteTimeUtc(path) < cutoff.UtcDateTime)
                yield return reference;
        }
    }

    private string PathFor(UploadStorageArea area, string reference)
    {
        if (!Guid.TryParseExact(reference, "N", out _))
            throw new InvalidDataException("The upload reference is invalid.");
        return Path.Combine(roots[area], reference);
    }
}
