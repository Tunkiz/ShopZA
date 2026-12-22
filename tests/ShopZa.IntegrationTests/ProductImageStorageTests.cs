using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;
using ShopZa.Infrastructure.Catalogue;

namespace ShopZa.IntegrationTests;

public sealed class ProductImageStorageTests
{
    [Fact]
    public async Task MissingStoredImageReturnsNullWhileOtherFailuresAreNotMasked()
    {
        var contentRoot = Path.Combine(Path.GetTempPath(), $"shopza-image-storage-{Guid.NewGuid():N}");
        Directory.CreateDirectory(contentRoot);
        try
        {
            var storage = new ProductImageStorage(new TestEnvironment(contentRoot),
                new ConfigurationBuilder().Build());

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

    private sealed class TestEnvironment(string contentRoot) : IHostEnvironment
    {
        public string EnvironmentName { get; set; } = "Development";
        public string ApplicationName { get; set; } = "ShopZa.Tests";
        public string ContentRootPath { get; set; } = contentRoot;
        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
    }
}
