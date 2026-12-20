using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;

namespace ShopZa.Infrastructure.Identity;

public sealed class VendorDocumentStorage
{
    private const long MaximumSizeBytes = 5 * 1024 * 1024;
    private readonly string rootPath;

    public VendorDocumentStorage(IHostEnvironment environment, IConfiguration configuration)
    {
        var configuredPath = configuration["VendorDocuments:StoragePath"];
        var storagePath = string.IsNullOrWhiteSpace(configuredPath)
            ? Path.Combine(environment.ContentRootPath, "App_Data", "vendor-documents")
            : Path.IsPathRooted(configuredPath)
                ? configuredPath
                : Path.Combine(environment.ContentRootPath, configuredPath);
        rootPath = Path.GetFullPath(storagePath);
        var webRootPath = Path.GetFullPath(Path.Combine(environment.ContentRootPath, "wwwroot"));
        var relativeToWebRoot = Path.GetRelativePath(webRootPath, rootPath);
        if (relativeToWebRoot == "." || (!Path.IsPathRooted(relativeToWebRoot) &&
            relativeToWebRoot != ".." && !relativeToWebRoot.StartsWith($"..{Path.DirectorySeparatorChar}", StringComparison.Ordinal)))
            throw new InvalidOperationException("Vendor document storage must be outside the public web root.");
    }

    public async Task<StoredVendorDocument> SaveAsync(
        Stream content, string contentType, CancellationToken cancellationToken)
    {
        var expectedType = contentType switch
        {
            "application/pdf" => "pdf",
            "image/jpeg" => "jpg",
            "image/png" => "png",
            _ => throw new InvalidDataException("Only PDF, JPEG, and PNG documents are accepted.")
        };
        await using var buffer = new MemoryStream();
        var chunk = new byte[81920];
        int bytesRead;
        while ((bytesRead = await content.ReadAsync(chunk, cancellationToken)) > 0)
        {
            if (buffer.Length + bytesRead > MaximumSizeBytes)
                throw new InvalidDataException("The document must be between 1 byte and 5 MB.");
            await buffer.WriteAsync(chunk.AsMemory(0, bytesRead), cancellationToken);
        }
        if (buffer.Length == 0)
            throw new InvalidDataException("The document must be between 1 byte and 5 MB.");
        if (!HasValidSignature(buffer.GetBuffer().AsSpan(0, checked((int)buffer.Length)), expectedType))
            throw new InvalidDataException("The file contents do not match the declared document type.");

        Directory.CreateDirectory(rootPath);
        var reference = Guid.NewGuid().ToString("N");
        var path = Path.Combine(rootPath, reference);
        await File.WriteAllBytesAsync(path, buffer.ToArray(), cancellationToken);
        return new StoredVendorDocument(reference, buffer.Length);
    }

    public sealed record StoredVendorDocument(string Reference, long SizeBytes);

    public Task<Stream> OpenReadAsync(string reference)
    {
        if (!Guid.TryParseExact(reference, "N", out _))
            throw new InvalidDataException("The stored document reference is invalid.");
        var path = Path.Combine(rootPath, reference);
        Stream file = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read, 81920,
            FileOptions.Asynchronous | FileOptions.SequentialScan);
        return Task.FromResult(file);
    }

    public Task DeleteAsync(string reference)
    {
        if (!Guid.TryParseExact(reference, "N", out _))
            throw new InvalidDataException("The stored document reference is invalid.");
        var path = Path.Combine(rootPath, reference);
        if (File.Exists(path)) File.Delete(path);
        return Task.CompletedTask;
    }

    private static bool HasValidSignature(ReadOnlySpan<byte> bytes, string type) => type switch
    {
        "pdf" => bytes.StartsWith("%PDF-"u8),
        "jpg" => bytes.Length >= 3 && bytes[0] == 0xFF && bytes[1] == 0xD8 && bytes[2] == 0xFF,
        "png" => bytes.StartsWith(new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A }),
        _ => false
    };
}
