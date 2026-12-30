using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;
using ShopZa.Infrastructure.Uploads;
using ShopZa.Infrastructure.Vendors;
using SkiaSharp;

namespace ShopZa.IntegrationTests;

public sealed class VendorDocumentStorageTests
{
    [Fact]
    public async Task DetectsDocumentTypeFromBytesAndPreservesScannedPdf()
    {
        var root = Path.Combine(Path.GetTempPath(), $"shopza-document-storage-{Guid.NewGuid():N}");
        Directory.CreateDirectory(root);
        try
        {
            var storage = CreateStorage(root);
            var bytes = "%PDF-1.4\ntest"u8.ToArray();
            await using var input = new MemoryStream(bytes);
            var stored = await storage.SaveAsync(input, "image/png", CancellationToken.None);
            Assert.Equal("application/pdf", stored.ContentType);

            await using (var result = await storage.OpenReadAsync(stored.Reference))
            {
                using var buffer = new MemoryStream();
                await result.CopyToAsync(buffer);
                Assert.Equal(bytes, buffer.ToArray());
            }

            await storage.DeleteAsync(stored.Reference);
            await Assert.ThrowsAsync<FileNotFoundException>(() => storage.OpenReadAsync(stored.Reference));
        }
        finally
        {
            Directory.Delete(root, true);
        }
    }

    [Fact]
    public async Task ReEncodedDocumentImageKeepsItsResolution()
    {
        var root = Path.Combine(Path.GetTempPath(), $"shopza-document-storage-{Guid.NewGuid():N}");
        Directory.CreateDirectory(root);
        try
        {
            using var source = new SKBitmap(3000, 10);
            source.Erase(SKColors.White);
            using var image = source.Encode(SKEncodedImageFormat.Png, 100);
            await using var input = new MemoryStream(image.ToArray());
            var storage = CreateStorage(root);
            var stored = await storage.SaveAsync(input, "image/png", CancellationToken.None);
            await using var saved = await storage.OpenReadAsync(stored.Reference);
            using var result = SKBitmap.Decode(saved);
            Assert.Equal(3000, result.Width);
            Assert.Equal(10, result.Height);
        }
        finally
        {
            Directory.Delete(root, true);
        }
    }

    [Fact]
    public async Task RejectsDisallowedBytesAndOversizedContent()
    {
        var root = Path.Combine(Path.GetTempPath(), $"shopza-document-storage-{Guid.NewGuid():N}");
        Directory.CreateDirectory(root);
        try
        {
            var storage = CreateStorage(root);
            await using var invalid = new MemoryStream("not a document"u8.ToArray());
            await Assert.ThrowsAsync<InvalidDataException>(
                () => storage.SaveAsync(invalid, "application/pdf", CancellationToken.None));

            await using var oversized = new MemoryStream(new byte[5 * 1024 * 1024 + 1]);
            await Assert.ThrowsAsync<InvalidDataException>(
                () => storage.SaveAsync(oversized, "application/pdf", CancellationToken.None));
            Assert.Empty(Directory.GetFileSystemEntries(root));
        }
        finally
        {
            Directory.Delete(root, true);
        }
    }

    private static VendorDocumentStorage CreateStorage(string root) =>
        new(new LocalFileStore(new TestEnvironment(root), new ConfigurationBuilder().Build()),
            new UploadContentProcessor(new CleanScanner(), new SkiaSharpImageProcessor()));

    private sealed class TestEnvironment(string root) : IHostEnvironment
    {
        public string EnvironmentName { get; set; } = "Development";
        public string ApplicationName { get; set; } = "ShopZa.Tests";
        public string ContentRootPath { get; set; } = root;
        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
    }

    private sealed class CleanScanner : IUploadScanner
    {
        public Task ScanAsync(Stream content, CancellationToken cancellationToken) => Task.CompletedTask;
    }
}
