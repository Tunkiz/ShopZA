using Microsoft.Extensions.Configuration;
using ShopZa.Infrastructure.Uploads;

namespace ShopZa.IntegrationTests;

internal sealed class TestUploadScanner : IUploadScanner
{
    private readonly IUploadScanner? realScanner;
    public Exception? Failure { get; set; }

    public TestUploadScanner()
    {
        var port = Environment.GetEnvironmentVariable("SHOPZA_TEST_CLAMAV_PORT");
        if (!string.IsNullOrWhiteSpace(port))
            realScanner = new ClamAvUploadScanner(new ConfigurationBuilder().AddInMemoryCollection(
                new Dictionary<string, string?>
                {
                    ["Uploads:ScannerHost"] = "127.0.0.1",
                    ["Uploads:ScannerPort"] = port
                }).Build());
    }

    public Task ScanAsync(Stream content, CancellationToken cancellationToken)
    {
        if (Failure is not null)
            return Task.FromException(Failure);
        return realScanner?.ScanAsync(content, cancellationToken) ?? Task.CompletedTask;
    }
}
