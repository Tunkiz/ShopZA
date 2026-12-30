using System.Diagnostics;
using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using ShopZa.Contracts.Identity;
using ShopZa.Infrastructure.Identity;
using ShopZa.Infrastructure.Persistence;
using ShopZa.Infrastructure.Uploads;

namespace ShopZa.IntegrationTests;

public sealed partial class VendorOnboardingTests
{
    private static async Task VerifyIsolatedRestoreAsync(
        WebApplicationFactory<Program> source, string sourcePath, ShopZaUser owner, ShopZaUser seller,
        Guid productId, string container)
    {
        var sourceConnection = new NpgsqlConnectionStringBuilder(
            Environment.GetEnvironmentVariable("SHOPZA_TEST_CONNECTION"));
        if (sourceConnection.Database is null ||
            !sourceConnection.Database.StartsWith("shopza_s10_", StringComparison.Ordinal))
            throw new InvalidOperationException("The restore drill requires a disposable shopza_s10_ database.");
        var databaseUser = sourceConnection.Username;
        if (string.IsNullOrWhiteSpace(databaseUser))
            throw new InvalidOperationException("The restore drill requires an explicit database user.");
        byte[] sourceImage;
        await using (var scope = source.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ShopZaDbContext>();
            var reference = await db.ProductImages.Where(item => item.ProductId == productId &&
                item.ScanStatus == UploadScanStatus.Clean).Select(item => item.StorageReference).SingleAsync();
            await using var image = scope.ServiceProvider.GetRequiredService<IFileStore>()
                .OpenRead(UploadStorageArea.ProductImages, reference);
            using var buffer = new MemoryStream();
            await image.CopyToAsync(buffer);
            sourceImage = buffer.ToArray();
        }
        var restoredDatabase = $"shopza_s10_restore_{Guid.NewGuid():N}";
        var root = Path.Combine(Path.GetTempPath(), $"shopza-restore-{Guid.NewGuid():N}");
        var copiedUploads = Path.Combine(root, "uploads");
        var dump = Path.Combine(root, "database.dump");
        var created = false;
        try
        {
            Directory.CreateDirectory(root);
            await RunPodmanAsync(["exec", container, "createdb", "-U", databaseUser, restoredDatabase]);
            created = true;
            await RunPodmanAsync(["exec", container, "pg_dump", "-U", databaseUser, "-Fc",
                sourceConnection.Database], output: dump);
            CopyUploads(sourcePath, copiedUploads);
            await RunPodmanAsync(["exec", "-i", container, "pg_restore", "-U", databaseUser, "-d",
                restoredDatabase, "--no-owner", "--no-acl"], input: dump);

            sourceConnection.Database = restoredDatabase;
            using var restoredRoot = new ShopZaApiFactory(sourceConnection.ConnectionString);
            using var restored = restoredRoot.WithWebHostBuilder(builder => builder.ConfigureAppConfiguration(
                (_, configuration) => configuration.AddInMemoryCollection(new Dictionary<string, string?>
                {
                    ["VendorAuthentication:Mode"] = "PasswordOnly",
                    ["VendorDocuments:StoragePath"] = copiedUploads,
                    ["ProductImages:StoragePath"] = Path.Combine(copiedUploads, "images"),
                    ["Uploads:QuarantinePath"] = Path.Combine(copiedUploads, "quarantine"),
                    ["Uploads:RetryEnabled"] = "false"
                })));
            using var ownerClient = Client(restored);
            await SetCsrfAsync(ownerClient);
            using (var login = await ownerClient.PostAsJsonAsync("/api/v1/vendors/auth/login",
                new LoginRequest(owner.Email!, Password)))
                Assert.Equal(HttpStatusCode.NoContent, login.StatusCode);

            Guid documentId;
            Guid imageId;
            await using (var scope = restored.Services.CreateAsyncScope())
            {
                var db = scope.ServiceProvider.GetRequiredService<ShopZaDbContext>();
                documentId = await (from document in db.VendorDocuments
                    join membership in db.VendorUsers on document.VendorId equals membership.VendorId
                    where membership.UserId == owner.Id && document.DocumentType == "BusinessRegistration" &&
                          document.ScanStatus == UploadScanStatus.Clean
                    select document.Id).SingleAsync();
                imageId = await db.ProductImages.Where(item => item.ProductId == productId &&
                    item.ScanStatus == UploadScanStatus.Clean).Select(item => item.Id).SingleAsync();
            }
            using (var document = await ownerClient.GetAsync($"/api/v1/vendors/me/documents/{documentId}"))
            {
                Assert.Equal(HttpStatusCode.OK, document.StatusCode);
                Assert.Equal("%PDF-1.4\nproof"u8.ToArray(), await document.Content.ReadAsByteArrayAsync());
            }
            using var sellerClient = Client(restored);
            await SetCsrfAsync(sellerClient);
            using (var login = await sellerClient.PostAsJsonAsync("/api/v1/vendors/auth/login",
                new LoginRequest(seller.Email!, Password)))
                Assert.Equal(HttpStatusCode.NoContent, login.StatusCode);
            using var image = await sellerClient.GetAsync($"/api/v1/vendors/me/products/{productId}/images/{imageId}");
            Assert.Equal(HttpStatusCode.OK, image.StatusCode);
            Assert.Equal("image/png", image.Content.Headers.ContentType?.MediaType);
            Assert.Equal(sourceImage, await image.Content.ReadAsByteArrayAsync());
        }
        finally
        {
            try
            {
                if (created)
                    await RunPodmanAsync(["exec", container, "dropdb", "-U", databaseUser, "--force", "--if-exists", restoredDatabase]);
            }
            finally
            {
                if (Directory.Exists(root)) Directory.Delete(root, recursive: true);
            }
        }
    }

    private static void CopyUploads(string source, string destination)
    {
        foreach (var path in Directory.EnumerateFiles(source, "*", SearchOption.AllDirectories))
        {
            var target = Path.Combine(destination, Path.GetRelativePath(source, path));
            Directory.CreateDirectory(Path.GetDirectoryName(target)!);
            File.Copy(path, target);
        }
    }

    private static async Task RunPodmanAsync(string[] arguments, string? input = null, string? output = null)
    {
        var start = new ProcessStartInfo("podman")
        {
            UseShellExecute = false, RedirectStandardInput = input is not null,
            RedirectStandardOutput = true, RedirectStandardError = true
        };
        foreach (var argument in arguments) start.ArgumentList.Add(argument);
        using var process = Process.Start(start) ?? throw new InvalidOperationException("Could not start Podman.");
        using var timeout = new CancellationTokenSource(TimeSpan.FromMinutes(2));
        var stderr = process.StandardError.ReadToEndAsync();
        await using var target = output is null ? null : File.Create(output);
        var stdout = target is null
            ? process.StandardOutput.ReadToEndAsync()
            : process.StandardOutput.BaseStream.CopyToAsync(target, timeout.Token);
        try
        {
            if (input is not null)
            {
                await using var source = File.OpenRead(input);
                await source.CopyToAsync(process.StandardInput.BaseStream, timeout.Token);
                process.StandardInput.Close();
            }
            await process.WaitForExitAsync(timeout.Token);
            await stdout;
        }
        catch
        {
            if (!process.HasExited)
            {
                process.Kill(entireProcessTree: true);
                await process.WaitForExitAsync();
            }
            throw;
        }
        var error = await stderr;
        if (process.ExitCode != 0) throw new InvalidOperationException($"Podman restore drill failed: {error}");
    }
}
