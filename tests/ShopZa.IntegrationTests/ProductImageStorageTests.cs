using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;
using System.Buffers.Binary;
using ShopZa.Infrastructure.Catalogue;
using ShopZa.Infrastructure.Uploads;
using SkiaSharp;

namespace ShopZa.IntegrationTests;

public sealed class ProductImageStorageTests
{
    [Fact]
    public async Task SaveReEncodesImageAndCreatesThumbnailOnlyAfterCleanScan()
    {
        var contentRoot = Path.Combine(Path.GetTempPath(), $"shopza-image-storage-{Guid.NewGuid():N}");
        Directory.CreateDirectory(contentRoot);
        try
        {
            using var source = new SKBitmap(100, 50);
            source.Erase(SKColors.White);
            using var data = source.Encode(SKEncodedImageFormat.Png, 100);
            await using var stream = new MemoryStream(data.ToArray());

            var storage = CreateStorage(contentRoot, new CleanUploadScanner());

            var saved = await storage.SaveAsync(stream, "application/octet-stream", CancellationToken.None);

            Assert.NotEqual(0, saved.SizeBytes);
            Assert.Equal("image/png", saved.ContentType);
            Assert.True(File.Exists(Path.Combine(contentRoot, "App_Data", "product-images", saved.Reference)));
            Assert.True(File.Exists(Path.Combine(contentRoot, "App_Data", "product-images", saved.Reference + ".thumb")));

            await storage.DeleteAsync(saved.Reference);
            Assert.False(File.Exists(Path.Combine(contentRoot, "App_Data", "product-images", saved.Reference)));
            Assert.False(File.Exists(Path.Combine(contentRoot, "App_Data", "product-images", saved.Reference + ".thumb")));
        }
        finally
        {
            Directory.Delete(contentRoot, true);
        }
    }

    [Fact]
    public async Task ReEncodingAppliesExifOrientationAndRemovesExif()
    {
        using var bitmap = new SKBitmap(20, 10);
        using (var canvas = new SKCanvas(bitmap))
        {
            canvas.Clear(SKColors.Red);
            using var paint = new SKPaint { Color = SKColors.Blue };
            canvas.DrawRect(10, 0, 10, 10, paint);
        }
        using var encoded = bitmap.Encode(SKEncodedImageFormat.Jpeg, 100);
        var jpeg = encoded.ToArray();
        byte[] exif =
        [
            0xff, 0xe1, 0x00, 0x22, 0x45, 0x78, 0x69, 0x66, 0, 0,
            0x49, 0x49, 0x2a, 0, 8, 0, 0, 0, 1, 0,
            0x12, 1, 3, 0, 1, 0, 0, 0, 6, 0, 0, 0, 0, 0, 0, 0
        ];
        var input = jpeg[..2].Concat(exif).Concat(jpeg[2..]).ToArray();
        var processor = new SkiaSharpImageProcessor();
        await using var stream = new MemoryStream(input);
        var processed = await processor.ProcessAsync(stream, 5 * 1024 * 1024, CancellationToken.None);
        using var result = SKBitmap.Decode(processed.DisplayBytes);

        Assert.Equal(10, result.Width);
        Assert.Equal(20, result.Height);
        Assert.True(result.GetPixel(5, 2).Red > result.GetPixel(5, 2).Blue);
        Assert.True(result.GetPixel(5, 17).Blue > result.GetPixel(5, 17).Red);
        Assert.DoesNotContain("Exif", System.Text.Encoding.Latin1.GetString(processed.DisplayBytes));
    }

    [Fact]
    public async Task CorruptImageWithValidSignatureIsRejected()
    {
        await using var stream = new MemoryStream(
            [0x89, 0x50, 0x4e, 0x47, 0x0d, 0x0a, 0x1a, 0x0a]);
        await Assert.ThrowsAsync<InvalidDataException>(() =>
            new SkiaSharpImageProcessor().ProcessAsync(stream, 5 * 1024 * 1024, CancellationToken.None));
    }

    [Fact]
    public async Task ImageOverPixelLimitIsRejectedBeforeDecode()
    {
        using var bitmap = new SKBitmap(1, 1);
        using var encoded = bitmap.Encode(SKEncodedImageFormat.Png, 100);
        var png = encoded.ToArray();
        BinaryPrimitives.WriteUInt32BigEndian(png.AsSpan(16, 4), 5001);
        BinaryPrimitives.WriteUInt32BigEndian(png.AsSpan(20, 4), 5000);
        uint crc = uint.MaxValue;
        foreach (var value in png.AsSpan(12, 17))
        {
            crc ^= value;
            for (var bit = 0; bit < 8; bit++)
                crc = (crc >> 1) ^ ((crc & 1) == 1 ? 0xedb88320u : 0);
        }
        BinaryPrimitives.WriteUInt32BigEndian(png.AsSpan(29, 4), ~crc);
        await using var stream = new MemoryStream(png);

        var error = await Assert.ThrowsAsync<InvalidDataException>(() =>
            new SkiaSharpImageProcessor().ProcessAsync(stream, 5 * 1024 * 1024, CancellationToken.None));
        Assert.Contains("pixel dimensions", error.Message);
    }

    [Fact]
    public async Task SaveDoesNotStoreImageWhenScannerRejectsIt()
    {
        var contentRoot = Path.Combine(Path.GetTempPath(), $"shopza-image-storage-{Guid.NewGuid():N}");
        Directory.CreateDirectory(contentRoot);
        try
        {
            using var source = new SKBitmap(20, 20);
            source.Erase(SKColors.White);
            using var data = source.Encode(SKEncodedImageFormat.Png, 100);
            await using var stream = new MemoryStream(data.ToArray());

            var storage = CreateStorage(contentRoot, new RejectedUploadScanner());

            await Assert.ThrowsAsync<InvalidDataException>(() =>
                storage.SaveAsync(stream, "image/png", CancellationToken.None));
            Assert.Empty(Directory.GetFileSystemEntries(contentRoot));
        }
        finally
        {
            Directory.Delete(contentRoot, true);
        }
    }

    [Fact]
    public async Task MissingStoredImageReturnsNullWhileOtherFailuresAreNotMasked()
    {
        var contentRoot = Path.Combine(Path.GetTempPath(), $"shopza-image-storage-{Guid.NewGuid():N}");
        Directory.CreateDirectory(contentRoot);
        try
        {
            var storage = CreateStorage(contentRoot, new CleanUploadScanner());

            Assert.Null(await storage.OpenReadAsync(Guid.NewGuid().ToString("N")));
            await Assert.ThrowsAsync<InvalidDataException>(() => storage.OpenReadAsync("not-a-reference"));

            var reference = Guid.NewGuid().ToString("N");
            Directory.CreateDirectory(Path.Combine(contentRoot, "App_Data", "product-images", reference));
            await Assert.ThrowsAnyAsync<UnauthorizedAccessException>(() => storage.OpenReadAsync(reference));
        }
        finally
        {
            Directory.Delete(contentRoot, true);
        }
    }

    [Fact]
    public void StorageAreasCannotShareAQuarantineDirectory()
    {
        var root = Path.Combine(Path.GetTempPath(), $"shopza-image-storage-{Guid.NewGuid():N}");
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["ProductImages:StoragePath"] = root,
            ["Uploads:QuarantinePath"] = root + Path.DirectorySeparatorChar
        }).Build();
        Assert.Throws<InvalidOperationException>(() => new LocalFileStore(new TestEnvironment(root), configuration));
    }

    private static ProductImageStorage CreateStorage(string root, IUploadScanner scanner) =>
        new(new LocalFileStore(new TestEnvironment(root), new ConfigurationBuilder().Build()),
            new UploadContentProcessor(scanner, new SkiaSharpImageProcessor()));

    private sealed class TestEnvironment(string contentRoot) : IHostEnvironment
    {
        public string EnvironmentName { get; set; } = "Development";
        public string ApplicationName { get; set; } = "ShopZa.Tests";
        public string ContentRootPath { get; set; } = contentRoot;
        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
    }

    private sealed class CleanUploadScanner : IUploadScanner
    {
        public Task ScanAsync(Stream content, CancellationToken cancellationToken) => Task.CompletedTask;
    }

    private sealed class RejectedUploadScanner : IUploadScanner
    {
        public Task ScanAsync(Stream content, CancellationToken cancellationToken) =>
            throw new InvalidDataException("The uploaded file failed the malware scan.");
    }
}
