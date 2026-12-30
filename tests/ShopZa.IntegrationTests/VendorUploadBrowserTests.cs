using System.Diagnostics;
using System.Net;
using System.Text;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using ShopZa.Infrastructure.Identity;
using ShopZa.Infrastructure.Persistence;
using ShopZa.Infrastructure.Uploads;

namespace ShopZa.IntegrationTests;

public sealed partial class VendorOnboardingTests
{
    [BrowserUploadFact]
    public async Task BrowserUploadsAreScannedPrivateAndServedToTheirOwner()
    {
        var storagePath = Path.Combine(Path.GetTempPath(), $"shopza-browser-documents-{Guid.NewGuid():N}");
        Directory.CreateDirectory(storagePath);
        var scannerFlag = Path.Combine(storagePath, "scanner-unavailable");
        using var root = new ShopZaApiFactory(Environment.GetEnvironmentVariable("SHOPZA_TEST_CONNECTION")!);
        using var factory = root.WithWebHostBuilder(builder =>
        {
            builder.ConfigureAppConfiguration((_, configuration) =>
                configuration.AddInMemoryCollection(new Dictionary<string, string?>
                {
                    ["VendorAuthentication:Mode"] = "PasswordOnly",
                    ["VendorOnboarding:AgreementVersion"] = "agreement-v1",
                    ["VendorDocuments:StoragePath"] = storagePath,
                    ["ProductImages:StoragePath"] = Path.Combine(storagePath, "images"),
                    ["Uploads:QuarantinePath"] = Path.Combine(storagePath, "quarantine"),
                    ["Uploads:RetryEnabled"] = "true",
                    ["Uploads:ScannerHost"] = "127.0.0.1",
                    ["Uploads:ScannerPort"] = Environment.GetEnvironmentVariable("SHOPZA_TEST_CLAMAV_PORT")
                }));
            builder.ConfigureServices(services => services.Configure<AntiforgeryOptions>(options =>
            {
                options.Cookie.Name = "ShopZa.Test.Antiforgery";
                options.Cookie.SecurePolicy = CookieSecurePolicy.None;
            }));
            builder.ConfigureServices(services => services.AddSingleton<IUploadScanner>(
                new BrowserUploadScanner(scannerFlag)));
            builder.ConfigureServices(services => services.AddTransient<IStartupFilter, BrowserClientAddressFilter>());
        });
        factory.UseKestrel(options => options.Listen(IPAddress.Loopback, 0));
        using var client = factory.CreateClient();
        ShopZaUser owner;
        ShopZaUser other;
        ShopZaUser seller;
        var sellerVendorId = Guid.NewGuid();
        var storeId = Guid.NewGuid();
        var categoryId = Guid.NewGuid();
        var productId = Guid.NewGuid();
        await using (var scope = factory.Services.CreateAsyncScope())
        {
            await scope.ServiceProvider.GetRequiredService<ShopZaDbContext>().Database.MigrateAsync();
            var users = scope.ServiceProvider.GetRequiredService<UserManager<ShopZaUser>>();
            owner = await CreateApplicantAsync(users);
            other = await CreateApplicantAsync(users);
            seller = other;
            Assert.True((await users.AddToRoleAsync(seller, "Vendor")).Succeeded);
            var db = scope.ServiceProvider.GetRequiredService<ShopZaDbContext>();
            db.Categories.Add(new Category { Id = categoryId, Name = "Browser category",
                Slug = $"browser-{categoryId:N}", IsActive = true, DisplayOrder = 0 });
            db.Vendors.Add(new Vendor
            {
                Id = sellerVendorId, BusinessName = "Browser seller", TradingName = "Browser seller",
                RegistrationNumber = "BROWSER-001", BusinessType = "Company", ContactPerson = "Seller",
                Email = seller.Email!, PhoneNumber = "+27115550100", City = "Johannesburg",
                Province = "Gauteng", Status = "Approved", VerificationStatus = "Verified",
                AgreementVersion = "v1",
                CreatedAt = DateTimeOffset.UtcNow, UpdatedAt = DateTimeOffset.UtcNow
            });
            db.VendorUsers.Add(new VendorUser { Id = Guid.NewGuid(), VendorId = sellerVendorId,
                UserId = seller.Id, Role = "Owner", Status = "Active" });
            db.VendorDocuments.Add(new VendorDocument
            {
                Id = Guid.NewGuid(), VendorId = sellerVendorId, DocumentType = "BankConfirmation",
                StorageReference = Guid.NewGuid().ToString("N"), FileName = "failed-bank.pdf",
                ContentType = "application/pdf", ScanStatus = UploadScanStatus.Failed,
                VerificationStatus = "Verified", SubmittedAt = DateTimeOffset.UtcNow
            });
            db.Stores.Add(new Store
            {
                Id = storeId, VendorId = sellerVendorId, Name = "Browser store", Slug = $"browser-{storeId:N}",
                Address = "1 Example Road", City = "Johannesburg", Province = "Gauteng",
                PhoneNumber = "+27115550100", MainCategory = "Food", OperatingHours = "{}",
                Status = "Approved", CreatedAt = DateTimeOffset.UtcNow, UpdatedAt = DateTimeOffset.UtcNow
            });
            db.Products.Add(new Product
            {
                Id = productId, StoreId = storeId, CategoryId = categoryId, Name = "Browser image test",
                Slug = $"browser-{productId:N}", Description = "A product for browser upload testing.",
                Sku = $"BROWSER-{productId:N}", Price = 10m, VatCategory = "Standard",
                Status = "Draft", CollectionOnly = true, CreatedAt = DateTimeOffset.UtcNow,
                UpdatedAt = DateTimeOffset.UtcNow
            });
            await db.SaveChangesAsync();
        }

        try
        {
            var address = factory.Services.GetRequiredService<IServer>().Features
                .Get<IServerAddressesFeature>()!.Addresses.Single();
            var directory = new DirectoryInfo(AppContext.BaseDirectory);
            while (directory is not null &&
                   !File.Exists(Path.Combine(directory.FullName, "tests", "e2e", "scripts", "upload-journey.mjs")))
                directory = directory.Parent;
            Assert.NotNull(directory);
            var start = new ProcessStartInfo("node")
            {
                WorkingDirectory = directory.FullName,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false
            };
            start.ArgumentList.Add(Path.Combine(directory.FullName, "tests", "e2e", "scripts", "upload-journey.mjs"));
            start.Environment["SHOPZA_API_TARGET"] = address;
            start.Environment["SHOPZA_E2E_OWNER"] = owner.Email!;
            start.Environment["SHOPZA_E2E_OTHER"] = other.Email!;
            start.Environment["SHOPZA_E2E_PRODUCT"] = productId.ToString();
            start.Environment["SHOPZA_E2E_IMAGE"] = Convert.ToBase64String(UploadTestImages.JpegWithGps());
            start.Environment["SHOPZA_E2E_PASSWORD"] = Password;
            start.Environment["SHOPZA_E2E_SCANNER_FLAG"] = scannerFlag;
            using var process = Process.Start(start) ?? throw new InvalidOperationException("Could not start browser test.");
            var stdout = process.StandardOutput.ReadToEndAsync();
            var stderr = process.StandardError.ReadToEndAsync();
            using var timeout = new CancellationTokenSource(TimeSpan.FromMinutes(5));
            try
            {
                await process.WaitForExitAsync(timeout.Token);
            }
            catch (OperationCanceledException)
            {
                process.Kill(entireProcessTree: true);
                await process.WaitForExitAsync();
                throw;
            }
            Assert.True(process.ExitCode == 0,
                $"Browser journey failed with exit code {process.ExitCode}:\n{await stdout}\n{await stderr}");
            await using (var scope = factory.Services.CreateAsyncScope())
            {
                var db = scope.ServiceProvider.GetRequiredService<ShopZaDbContext>();
                var reference = await db.ProductImages.Where(item => item.ProductId == productId &&
                    item.ScanStatus == UploadScanStatus.Clean).Select(item => item.StorageReference).SingleAsync();
                var stored = await File.ReadAllBytesAsync(Path.Combine(storagePath, "images", reference));
                var thumbnail = await File.ReadAllBytesAsync(Path.Combine(storagePath, "images", reference + ".thumb"));
                Assert.DoesNotContain("Exif\0\0", Encoding.Latin1.GetString(stored));
                Assert.DoesNotContain("Exif\0\0", Encoding.Latin1.GetString(thumbnail));
            }
            var restoreContainer = Environment.GetEnvironmentVariable("SHOPZA_RESTORE_POSTGRES_CONTAINER");
            if (!string.IsNullOrWhiteSpace(restoreContainer))
                await VerifyIsolatedRestoreAsync(factory, storagePath, owner, seller, productId, restoreContainer);
        }
        finally
        {
            await using var scope = factory.Services.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<ShopZaDbContext>();
            var vendorIds = await db.VendorUsers.Where(item =>
                    item.UserId == owner.Id || item.UserId == other.Id || item.UserId == seller.Id)
                .Select(item => item.VendorId).ToListAsync();
            await db.Products.Where(item => item.Id == productId).ExecuteDeleteAsync();
            await db.Vendors.Where(item => vendorIds.Contains(item.Id)).ExecuteDeleteAsync();
            var users = scope.ServiceProvider.GetRequiredService<UserManager<ShopZaUser>>();
            Assert.True((await users.DeleteAsync(owner)).Succeeded);
            Assert.True((await users.DeleteAsync(other)).Succeeded);
            await db.Categories.Where(item => item.Id == categoryId).ExecuteDeleteAsync();
            if (Directory.Exists(storagePath)) Directory.Delete(storagePath, recursive: true);
        }
    }
}

internal sealed class BrowserClientAddressFilter : IStartupFilter
{
    public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> next) => app =>
    {
        app.Use(async (context, following) =>
        {
            if (IPAddress.TryParse(context.Request.Headers["X-Test-Client-Address"].ToString(), out var address))
                context.Connection.RemoteIpAddress = address;
            await following(context);
        });
        next(app);
    };
}

internal sealed class BrowserUploadScanner(string unavailableFlag) : IUploadScanner
{
    private readonly TestUploadScanner scanner = new();

    public Task ScanAsync(Stream content, CancellationToken cancellationToken) =>
        File.Exists(unavailableFlag)
            ? Task.FromException(new UploadScannerUnavailableException("Test scanner outage."))
            : scanner.ScanAsync(content, cancellationToken);
}

public sealed class BrowserUploadFactAttribute : FactAttribute
{
    public BrowserUploadFactAttribute()
    {
        if (Environment.GetEnvironmentVariable("SHOPZA_BROWSER_UPLOAD_E2E") != "1" ||
            string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("SHOPZA_TEST_CONNECTION")) ||
            string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("SHOPZA_TEST_CLAMAV_PORT")))
            Skip = "Set SHOPZA_BROWSER_UPLOAD_E2E, SHOPZA_TEST_CONNECTION and SHOPZA_TEST_CLAMAV_PORT.";
    }
}
