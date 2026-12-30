using System.Net;
using System.Security.Cryptography;
using Npgsql;
using static ShopZa.IntegrationTests.PodmanTestProcess;

namespace ShopZa.IntegrationTests;

internal static class PodmanUploadPersistence
{
    public static async Task VerifyAsync(string publishedApi, string uploadPath, Guid productId, Guid imageId,
        byte[] expected)
    {
        if (!File.Exists(Path.Combine(publishedApi, "ShopZa.Api.dll")))
            throw new InvalidOperationException("SHOPZA_PODMAN_PUBLISH_PATH must contain a published API.");
        var host = Environment.GetEnvironmentVariable("SHOPZA_PODMAN_POSTGRES_HOST");
        var network = Environment.GetEnvironmentVariable("SHOPZA_PODMAN_NETWORK");
        if (string.IsNullOrWhiteSpace(host) || string.IsNullOrWhiteSpace(network))
            throw new InvalidOperationException("Set SHOPZA_PODMAN_POSTGRES_HOST and SHOPZA_PODMAN_NETWORK.");
        var connection = new NpgsqlConnectionStringBuilder(
            Environment.GetEnvironmentVariable("SHOPZA_TEST_CONNECTION")) { Host = host };
        if (connection.Database is null || !connection.Database.StartsWith("shopza_s10_", StringComparison.Ordinal))
            throw new InvalidOperationException("The container drill requires a disposable shopza_s10_ database.");

        var id = Guid.NewGuid().ToString("N");
        var volume = $"shopza-s10-volume-{id}";
        var initializer = $"shopza-s10-init-{id}";
        var api = $"shopza-s10-api-{id}";
        const string image = "mcr.microsoft.com/dotnet/aspnet:10.0";
        var volumeCreated = false;
        var initializerCreated = false;
        var apiCreated = false;
        try
        {
            await RunPodmanAsync(["volume", "create", volume]);
            volumeCreated = true;
            await RunPodmanAsync(["create", "--name", initializer, "--user", "0", "--volume",
                $"{volume}:/uploads", "--entrypoint", "/bin/sh", image, "-c", "sleep 300"]);
            initializerCreated = true;
            await RunPodmanAsync(["start", initializer]);
            await RunPodmanAsync(["cp", uploadPath + Path.DirectorySeparatorChar + ".", $"{initializer}:/uploads"]);
            await RunPodmanAsync(["exec", initializer, "chown", "-R", "1654:1654", "/uploads"]);
            await RunPodmanAsync(["rm", "-f", initializer]);
            initializerCreated = false;

            var environment = new Dictionary<string, string>
            {
                ["ConnectionStrings__ShopZa"] = connection.ConnectionString,
                ["EmailVerification__HashKey"] = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32))
            };
            for (var iteration = 0; iteration < 2; iteration++)
            {
                await RunPodmanAsync(["create", "--name", api, "--user", "1654:1654", "--network", network,
                    "--publish", "127.0.0.1::8080", "--volume", $"{publishedApi}:/app:ro",
                    "--volume", $"{volume}:/uploads", "--workdir", "/app",
                    "--env", "ASPNETCORE_ENVIRONMENT=Development", "--env", "ASPNETCORE_URLS=http://+:8080",
                    "--env", "ConnectionStrings__ShopZa", "--env", "EmailVerification__HashKey",
                    "--env", "ProductImages__StoragePath=/uploads",
                    "--env", "VendorDocuments__StoragePath=/uploads/vendor-documents",
                    "--env", "Uploads__QuarantinePath=/uploads/quarantine", "--env", "Uploads__RetryEnabled=false",
                    "--entrypoint", "dotnet", image, "ShopZa.Api.dll"], environment: environment);
                apiCreated = true;
                await RunPodmanAsync(["start", api]);
                var address = (await RunPodmanAsync(["port", api, "8080/tcp"])).Trim();
                using var client = new HttpClient { BaseAddress = new Uri($"http://{address}"),
                    Timeout = TimeSpan.FromSeconds(3) };
                await WaitForReadyAsync(client);
                using var response = await client.GetAsync($"/api/v1/products/{productId}/images/{imageId}");
                Assert.Equal(HttpStatusCode.OK, response.StatusCode);
                Assert.Equal("image/jpeg", response.Content.Headers.ContentType?.MediaType);
                Assert.Equal(expected, await response.Content.ReadAsByteArrayAsync());
                await RunPodmanAsync(["rm", "-f", api]);
                apiCreated = false;
            }
        }
        finally
        {
            try
            {
                if (apiCreated) await RunPodmanAsync(["rm", "-f", api]);
            }
            finally
            {
                try
                {
                    if (initializerCreated) await RunPodmanAsync(["rm", "-f", initializer]);
                }
                finally
                {
                    if (volumeCreated) await RunPodmanAsync(["volume", "rm", volume]);
                }
            }
        }
    }

    private static async Task WaitForReadyAsync(HttpClient client)
    {
        var deadline = DateTimeOffset.UtcNow.AddSeconds(60);
        Exception? lastError = null;
        while (DateTimeOffset.UtcNow < deadline)
        {
            try
            {
                using var response = await client.GetAsync("/health");
                if (response.IsSuccessStatusCode) return;
                lastError = new InvalidOperationException($"Health check returned {(int)response.StatusCode}.");
            }
            catch (HttpRequestException exception) { lastError = exception; }
            catch (TaskCanceledException exception) { lastError = exception; }
            await Task.Delay(TimeSpan.FromSeconds(1));
        }
        throw new TimeoutException("The disposable API container did not become ready.", lastError);
    }
}
