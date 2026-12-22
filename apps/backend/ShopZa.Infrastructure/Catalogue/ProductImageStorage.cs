using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;

namespace ShopZa.Infrastructure.Catalogue;

public sealed class ProductImageStorage
{
    private const long MaximumSizeBytes = 5 * 1024 * 1024;
    private readonly string rootPath;

    public ProductImageStorage(IHostEnvironment environment, IConfiguration configuration)
    {
        var configuredPath = configuration["ProductImages:StoragePath"];
        var storagePath = string.IsNullOrWhiteSpace(configuredPath)
            ? Path.Combine(environment.ContentRootPath, "App_Data", "product-images")
            : Path.IsPathRooted(configuredPath)
                ? configuredPath
                : Path.Combine(environment.ContentRootPath, configuredPath);
        rootPath = Path.GetFullPath(storagePath);
        var webRootPath = Path.GetFullPath(Path.Combine(environment.ContentRootPath, "wwwroot"));
        var relativeToWebRoot = Path.GetRelativePath(webRootPath, rootPath);
        if (relativeToWebRoot == "." || (!Path.IsPathRooted(relativeToWebRoot) &&
            relativeToWebRoot != ".." &&
            !relativeToWebRoot.StartsWith($"..{Path.DirectorySeparatorChar}", StringComparison.Ordinal)))
            throw new InvalidOperationException("Product image storage must be outside the public web root.");
    }

    public async Task<(string Reference, long SizeBytes)> SaveAsync(
        Stream content, string contentType, CancellationToken cancellationToken)
    {
        var expectedType = contentType switch
        {
            "image/jpeg" => "jpg",
            "image/png" => "png",
            "image/webp" => "webp",
            _ => throw new InvalidDataException("Only JPEG, PNG, and WebP images are accepted.")
        };
        await using var buffer = new MemoryStream();
        var chunk = new byte[81920];
        int bytesRead;
        while ((bytesRead = await content.ReadAsync(chunk, cancellationToken)) > 0)
        {
            if (buffer.Length + bytesRead > MaximumSizeBytes)
                throw new InvalidDataException("The image must be 5 MB or smaller.");
            await buffer.WriteAsync(chunk.AsMemory(0, bytesRead), cancellationToken);
        }
        if (buffer.Length == 0 ||
            !HasValidSignature(buffer.GetBuffer().AsSpan(0, checked((int)buffer.Length)), expectedType))
            throw new InvalidDataException("The image contents do not match the declared image type.");

        Directory.CreateDirectory(rootPath);
        var reference = Guid.NewGuid().ToString("N");
        await File.WriteAllBytesAsync(Path.Combine(rootPath, reference), buffer.ToArray(), cancellationToken);
        return (reference, buffer.Length);
    }

    public Task<Stream?> OpenReadAsync(string reference)
    {
        if (!Guid.TryParseExact(reference, "N", out _))
            throw new InvalidDataException("The stored image reference is invalid.");
        try
        {
            Stream file = new FileStream(Path.Combine(rootPath, reference), FileMode.Open, FileAccess.Read,
                FileShare.Read, 81920, FileOptions.Asynchronous | FileOptions.SequentialScan);
            return Task.FromResult<Stream?>(file);
        }
        catch (Exception exception) when (exception is FileNotFoundException or DirectoryNotFoundException)
        {
            return Task.FromResult<Stream?>(null);
        }
    }

    public Task DeleteAsync(string reference)
    {
        if (!Guid.TryParseExact(reference, "N", out _))
            throw new InvalidDataException("The stored image reference is invalid.");
        var path = Path.Combine(rootPath, reference);
        if (File.Exists(path)) File.Delete(path);
        return Task.CompletedTask;
    }

    private static bool HasValidSignature(ReadOnlySpan<byte> bytes, string type) => type switch
    {
        "jpg" => bytes.Length >= 3 && bytes[0] == 0xFF && bytes[1] == 0xD8 && bytes[2] == 0xFF,
        "png" => bytes.StartsWith(new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A }),
        "webp" => bytes.Length >= 12 && bytes[..4].SequenceEqual("RIFF"u8) &&
            bytes[8..12].SequenceEqual("WEBP"u8),
        _ => false
    };
}
