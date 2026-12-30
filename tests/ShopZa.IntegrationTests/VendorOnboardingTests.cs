using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using ShopZa.Application.Identity;
using ShopZa.Application.Vendors;
using ShopZa.Contracts.Identity;
using ShopZa.Contracts.Vendors;
using ShopZa.Infrastructure.Identity;
using ShopZa.Infrastructure.Persistence;
using ShopZa.Infrastructure.Uploads;

namespace ShopZa.IntegrationTests;

[Collection("PostgreSql")]
public sealed partial class VendorOnboardingTests
{
    private const string Password = "ValidPass1!";

    [PostgreSqlFact]
    public async Task ApplicantCanSubmitPrivatelyAndAdminApprovalEnablesStoreManagement()
    {
        var storagePath = Path.Combine(Path.GetTempPath(), $"shopza-vendor-documents-{Guid.NewGuid():N}");
        var scanner = new TestUploadScanner();
        using var root = new ShopZaApiFactory(Environment.GetEnvironmentVariable("SHOPZA_TEST_CONNECTION")!);
        using var factory = root.WithWebHostBuilder(builder =>
        {
            builder.ConfigureAppConfiguration((_, configuration) =>
                configuration.AddInMemoryCollection(new Dictionary<string, string?>
                {
                    ["VendorAuthentication:Mode"] = "PasswordOnly",
                    ["VendorOnboarding:AgreementVersion"] = "agreement-v1",
                    ["VendorDocuments:StoragePath"] = storagePath,
                    ["Uploads:QuarantinePath"] = Path.Combine(storagePath, "quarantine")
                }));
            builder.ConfigureServices(services => services.AddSingleton<IUploadScanner>(scanner));
            builder.ConfigureServices(services =>
                services.AddTransient<Microsoft.AspNetCore.Hosting.IStartupFilter, BrowserClientAddressFilter>());
        });
        await using (var scope = factory.Services.CreateAsyncScope())
            await scope.ServiceProvider.GetRequiredService<ShopZaDbContext>().Database.MigrateAsync();
        ShopZaUser applicant;
        ShopZaUser otherApplicant;
        ShopZaUser staff;
        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var users = scope.ServiceProvider.GetRequiredService<UserManager<ShopZaUser>>();
            applicant = await CreateApplicantAsync(users);
            otherApplicant = await CreateApplicantAsync(users);
            staff = await CreateApplicantAsync(users);
        }
        Guid? vendorId = null;
        try
        {
            using var client = Client(factory);
            await SetCsrfAsync(client);
            using var login = await client.PostAsJsonAsync("/api/v1/vendors/auth/login",
                new LoginRequest(applicant.Email!, Password));
            Assert.Equal(HttpStatusCode.NoContent, login.StatusCode);
            await SetCsrfAsync(client);

            var draft = new
            {
                businessName = "Test Foods (Pty) Ltd",
                tradingName = "Test Foods",
                registrationNumber = "2026/123456/07",
                vatNumber = (string?)null,
                businessType = "Company",
                contactPerson = "Test Owner",
                email = applicant.Email,
                phoneNumber = "+27115550100",
                businessAddress = "1 Example Road",
                city = "Johannesburg",
                province = "Gauteng",
                firstStore = new
                {
                    name = "Test Foods",
                    address = "1 Example Road",
                    city = "Johannesburg",
                    province = "Gauteng",
                    postalCode = "2000",
                    phoneNumber = "+27115550100",
                    mainCategory = "Food",
                    collectionEnabled = true,
                    operatingHours = new { },
                    serviceAreas = new[] { new { areaType = "City", areaValue = "Johannesburg" } }
                }
            };
            using var draftResponse = await client.PutAsJsonAsync("/api/v1/vendors/me", draft);
            Assert.True(draftResponse.StatusCode == HttpStatusCode.OK,
                $"Saving the application draft failed with {draftResponse.StatusCode}: {await draftResponse.Content.ReadAsStringAsync()}");
            using var draftJson = JsonDocument.Parse(await draftResponse.Content.ReadAsStringAsync());
            vendorId = draftJson.RootElement.GetProperty("id").GetGuid();

            Guid documentId = Guid.Empty;
            foreach (var type in new[] { "BusinessRegistration", "BankConfirmation", "AuthorizedPersonId" })
            {
                using var upload = await UploadDocumentAsync(client, type, "%PDF-1.4\nproof");
                Assert.True(upload.StatusCode == HttpStatusCode.OK,
                    $"Document upload failed with {upload.StatusCode}: {await upload.Content.ReadAsStringAsync()}");
                using var uploadJson = JsonDocument.Parse(await upload.Content.ReadAsStringAsync());
                Assert.Equal("Clean", uploadJson.RootElement.GetProperty("scanStatus").GetString());
                documentId = uploadJson.RootElement.GetProperty("id").GetGuid();
            }
            using (var invalid = await UploadDocumentAsync(client, "BankConfirmation", "not a pdf"))
                Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);

            if (!string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("SHOPZA_TEST_CLAMAV_PORT")))
            {
                var eicar = "X5O!P%@AP[4\\PZX54(P^)7CC)7}" + "$EICAR-STANDARD-ANTIVIRUS-TEST-FILE!$H+H*";
                var infectedPdf = "%PDF-1.4\n1 0 obj\n<< /Type /Catalog /Pages 2 0 R >>\nendobj\n" +
                    "2 0 obj\n<< /Type /Pages /Count 0 /Kids [] >>\nendobj\n" +
                    $"3 0 obj\n<< /Length {eicar.Length} >>\nstream\n{eicar}\nendstream\nendobj\n" +
                    "trailer\n<< /Root 1 0 R >>\n%%EOF\n";
                using var infected = await UploadDocumentAsync(client, "BankConfirmation", infectedPdf);
                Assert.Equal(HttpStatusCode.BadRequest, infected.StatusCode);
            }

            scanner.Failure = new UploadScannerUnavailableException("Test scanner unavailable.");
            using (var unavailable = await UploadDocumentAsync(client, "BankConfirmation", "%PDF-1.4\nproof"))
            {
                Assert.Equal(HttpStatusCode.Accepted, unavailable.StatusCode);
                using var pending = JsonDocument.Parse(await unavailable.Content.ReadAsStringAsync());
                Assert.Equal(UploadScanStatus.Pending, pending.RootElement.GetProperty("scanStatus").GetString());
                using var blocked = await client.GetAsync($"/api/v1/vendors/me/documents/{pending.RootElement.GetProperty("id").GetGuid()}");
                Assert.Equal(HttpStatusCode.NotFound, blocked.StatusCode);
            }
            await using (var scope = factory.Services.CreateAsyncScope())
                await Assert.ThrowsAsync<UploadScannerUnavailableException>(() =>
                    scope.ServiceProvider.GetRequiredService<PendingUploadProcessor>().ProcessOneAsync(CancellationToken.None));
            scanner.Failure = null;
            using (var competing = await UploadDocumentAsync(client, "BankConfirmation", "%PDF-1.4\nnew proof"))
                Assert.Equal(HttpStatusCode.Conflict, competing.StatusCode);
            await using (var scope = factory.Services.CreateAsyncScope())
                Assert.True(await scope.ServiceProvider.GetRequiredService<PendingUploadProcessor>()
                    .ProcessOneAsync(CancellationToken.None));

            scanner.Failure = new UploadScannerUnavailableException("Test scanner unavailable.");
            Guid pendingId;
            using (var pendingResponse = await UploadDocumentAsync(client, "BankConfirmation", "%PDF-1.4\nproof"))
            {
                Assert.Equal(HttpStatusCode.Accepted, pendingResponse.StatusCode);
                using var pending = JsonDocument.Parse(await pendingResponse.Content.ReadAsStringAsync());
                pendingId = pending.RootElement.GetProperty("id").GetGuid();
            }
            scanner.Failure = new InvalidDataException("Test malware detected.");
            await using (var scope = factory.Services.CreateAsyncScope())
            {
                var db = scope.ServiceProvider.GetRequiredService<ShopZaDbContext>();
                var queued = await db.PendingUploads.AsNoTracking().SingleAsync(item => item.Id == pendingId);
                var original = await db.VendorDocuments.AsNoTracking().SingleAsync(item =>
                    item.VendorId == vendorId && item.DocumentType == "BankConfirmation");
                Assert.True(await scope.ServiceProvider.GetRequiredService<PendingUploadProcessor>()
                    .ProcessOneAsync(CancellationToken.None));
                Assert.False(File.Exists(Path.Combine(storagePath, "quarantine", queued.StorageReference)));
                Assert.Equal(UploadScanStatus.Failed, await db.PendingUploads.AsNoTracking()
                    .Where(item => item.Id == pendingId).Select(item => item.Status).SingleAsync());
                Assert.True(File.Exists(Path.Combine(storagePath, original.StorageReference)));
            }
            scanner.Failure = null;
            using (var replacement = await UploadDocumentAsync(client, "BankConfirmation", "%PDF-1.4\nproof"))
                Assert.Equal(HttpStatusCode.OK, replacement.StatusCode);

            await using (var scope = factory.Services.CreateAsyncScope())
            {
                var db = scope.ServiceProvider.GetRequiredService<ShopZaDbContext>();
                var legacyReference = await db.VendorDocuments.Where(item => item.Id == documentId)
                    .Select(item => item.StorageReference).SingleAsync();
                await db.VendorDocuments.Where(item => item.Id == documentId)
                    .ExecuteUpdateAsync(setters => setters.SetProperty(item => item.ScanStatus, UploadScanStatus.Pending));
                var onboarding = scope.ServiceProvider.GetRequiredService<IVendorOnboardingService>();
                Assert.Null(await onboarding.OpenDocumentAsync(applicant.Id, null, documentId, CancellationToken.None));
                var migration = scope.ServiceProvider.GetRequiredService<LegacyUploadMigration>();
                var legacyPath = Path.Combine(storagePath, legacyReference);
                File.Move(legacyPath, legacyPath + ".test");
                Assert.Equal(1, await migration.RunAsync(CancellationToken.None));
                File.Move(legacyPath + ".test", legacyPath);
                scanner.Failure = new UploadScannerUnavailableException("Test scanner unavailable.");
                await Assert.ThrowsAsync<UploadScannerUnavailableException>(
                    () => migration.RunAsync(CancellationToken.None));
                scanner.Failure = null;
                Assert.Equal(UploadScanStatus.Pending, await db.VendorDocuments.Where(item => item.Id == documentId)
                    .Select(item => item.ScanStatus).SingleAsync());
                Assert.True(File.Exists(Path.Combine(storagePath, legacyReference)));
                Assert.Equal(0, await migration.RunAsync(CancellationToken.None));
                Assert.False(File.Exists(Path.Combine(storagePath, legacyReference)));

                var invalidDocument = await db.VendorDocuments.AsNoTracking().SingleAsync(item =>
                    item.VendorId == vendorId && item.DocumentType == "BankConfirmation");
                var invalidPath = Path.Combine(storagePath, invalidDocument.StorageReference);
                await File.WriteAllTextAsync(invalidPath, "invalid document");
                await db.VendorDocuments.Where(item => item.Id == invalidDocument.Id)
                    .ExecuteUpdateAsync(setters => setters.SetProperty(item => item.ScanStatus, UploadScanStatus.Pending));
                Assert.Equal(1, await migration.RunAsync(CancellationToken.None));
                Assert.Equal(UploadScanStatus.Failed, await db.VendorDocuments.Where(item => item.Id == invalidDocument.Id)
                    .Select(item => item.ScanStatus).SingleAsync());
                Assert.False(File.Exists(invalidPath));
                using (var replacement = await UploadDocumentAsync(client, "BankConfirmation", "%PDF-1.4\nproof"))
                    Assert.Equal(HttpStatusCode.OK, replacement.StatusCode);
                Assert.Equal(0, await migration.RunAsync(CancellationToken.None));

                db.VendorUsers.Add(new VendorUser
                {
                    Id = Guid.NewGuid(),
                    VendorId = vendorId.Value,
                    UserId = staff.Id,
                    Role = "Staff",
                    Status = "Active"
                });
                await db.SaveChangesAsync();
                var ownerDocument = await onboarding.OpenDocumentAsync(
                    applicant.Id, null, documentId, CancellationToken.None);
                Assert.NotNull(ownerDocument);
                await ownerDocument.Content.DisposeAsync();
                Assert.Null(await onboarding.OpenDocumentAsync(staff.Id, null, documentId, CancellationToken.None));
            }

            using var submit = await client.PostAsJsonAsync("/api/v1/vendors/me/submit",
                new { agreementVersion = "agreement-v1" });
            Assert.Equal(HttpStatusCode.NoContent, submit.StatusCode);

            await using (var scope = factory.Services.CreateAsyncScope())
            {
                var db = scope.ServiceProvider.GetRequiredService<ShopZaDbContext>();
                await db.VendorDocuments.Where(document => document.VendorId == vendorId &&
                        document.DocumentType == "BankConfirmation")
                    .ExecuteUpdateAsync(setters => setters.SetProperty(document => document.ScanStatus, UploadScanStatus.Failed));
            }
            using (var application = await client.GetAsync("/api/v1/vendors/me"))
            {
                using var applicationJson = JsonDocument.Parse(await application.Content.ReadAsStringAsync());
                var failed = applicationJson.RootElement.GetProperty("documents").EnumerateArray()
                    .Single(document => document.GetProperty("documentType").GetString() == "BankConfirmation");
                Assert.Equal("Failed", failed.GetProperty("scanStatus").GetString());
            }
            using (var replacement = await UploadDocumentAsync(client, "BankConfirmation", "%PDF-1.4\nproof"))
                Assert.Equal(HttpStatusCode.OK, replacement.StatusCode);

            await using (var scope = factory.Services.CreateAsyncScope())
            {
                var db = scope.ServiceProvider.GetRequiredService<ShopZaDbContext>();
                await db.Vendors.Where(vendor => vendor.Id == vendorId)
                    .ExecuteUpdateAsync(setters => setters.SetProperty(vendor => vendor.Status, "UnderReview"));
            }
            using (var replacement = await UploadDocumentAsync(client, "BankConfirmation", "%PDF-1.4\nproof"))
                Assert.Equal(HttpStatusCode.BadRequest, replacement.StatusCode);
            await using (var scope = factory.Services.CreateAsyncScope())
            {
                var db = scope.ServiceProvider.GetRequiredService<ShopZaDbContext>();
                await db.VendorDocuments.Where(document => document.VendorId == vendorId &&
                        document.DocumentType == "BankConfirmation")
                    .ExecuteUpdateAsync(setters => setters.SetProperty(document => document.ScanStatus, UploadScanStatus.Failed));
            }
            using (var replacement = await UploadDocumentAsync(client, "BankConfirmation", "%PDF-1.4\nproof"))
                Assert.Equal(HttpStatusCode.OK, replacement.StatusCode);

            await using (var scope = factory.Services.CreateAsyncScope())
            {
                var onboarding = scope.ServiceProvider.GetRequiredService<IVendorOnboardingService>();
                foreach (var item in await scope.ServiceProvider.GetRequiredService<ShopZaDbContext>()
                             .VendorDocuments.Where(document => document.VendorId == vendorId)
                             .Select(document => new { document.Id }).ToListAsync())
                    Assert.Equal(VendorReviewResult.Success, await onboarding.ReviewDocumentAsync(
                        Guid.NewGuid(), vendorId!.Value, item.Id, true, null, CancellationToken.None));
                Assert.Equal(VendorReviewResult.Success, await onboarding.ReviewVendorAsync(
                    Guid.NewGuid(), vendorId!.Value, true, null, CancellationToken.None));
            }
            await using (var scope = factory.Services.CreateAsyncScope())
            {
                var users = scope.ServiceProvider.GetRequiredService<UserManager<ShopZaUser>>();
                var approvedUser = await users.FindByIdAsync(applicant.Id.ToString());
                Assert.NotNull(approvedUser);
                Assert.True(await users.IsInRoleAsync(approvedUser, "Vendor"));
                Assert.False(await users.IsInRoleAsync(approvedUser, "VendorApplicant"));
            }

            await SetCsrfAsync(client);
            using var reLogin = await client.PostAsJsonAsync("/api/v1/vendors/auth/login",
                new LoginRequest(applicant.Email!, Password));
            Assert.Equal(HttpStatusCode.NoContent, reLogin.StatusCode);
            await SetCsrfAsync(client);
            using var approved = await client.GetAsync("/api/v1/vendors/me");
            Assert.Equal(HttpStatusCode.OK, approved.StatusCode);
            using var approvedJson = JsonDocument.Parse(await approved.Content.ReadAsStringAsync());
            Assert.Equal("Approved", approvedJson.RootElement.GetProperty("status").GetString());
            client.DefaultRequestHeaders.Add("X-Test-Client-Address", "127.0.0.4");

            using (var unneeded = await UploadDocumentAsync(client, "BankConfirmation", "%PDF-1.4\nproof"))
                Assert.Equal(HttpStatusCode.BadRequest, unneeded.StatusCode);
            Guid bankDocumentId;
            await using (var scope = factory.Services.CreateAsyncScope())
            {
                var db = scope.ServiceProvider.GetRequiredService<ShopZaDbContext>();
                bankDocumentId = await db.VendorDocuments.Where(item => item.VendorId == vendorId &&
                    item.DocumentType == "BankConfirmation").Select(item => item.Id).SingleAsync();
                await db.VendorDocuments.Where(item => item.Id == bankDocumentId)
                    .ExecuteUpdateAsync(setters => setters.SetProperty(item => item.ScanStatus, UploadScanStatus.Failed));
            }
            scanner.Failure = new UploadScannerUnavailableException("Test scanner unavailable.");
            using (var pending = await UploadDocumentAsync(client, "BankConfirmation", "%PDF-1.4\nreplacement"))
                Assert.Equal(HttpStatusCode.Accepted, pending.StatusCode);
            await using (var scope = factory.Services.CreateAsyncScope())
            {
                var vendor = await scope.ServiceProvider.GetRequiredService<ShopZaDbContext>().Vendors
                    .AsNoTracking().SingleAsync(item => item.Id == vendorId);
                Assert.Equal("Approved", vendor.Status);
                Assert.Equal("Pending", vendor.VerificationStatus);
            }
            scanner.Failure = null;
            await using (var scope = factory.Services.CreateAsyncScope())
                Assert.True(await scope.ServiceProvider.GetRequiredService<PendingUploadProcessor>()
                    .ProcessOneAsync(CancellationToken.None));
            await using (var scope = factory.Services.CreateAsyncScope())
            {
                var onboarding = scope.ServiceProvider.GetRequiredService<IVendorOnboardingService>();
                Assert.Equal(VendorReviewResult.Success, await onboarding.ReviewDocumentAsync(
                    Guid.NewGuid(), vendorId!.Value, bankDocumentId, false, "Replacement needs correction",
                    CancellationToken.None));
                var vendor = await scope.ServiceProvider.GetRequiredService<ShopZaDbContext>().Vendors
                    .AsNoTracking().SingleAsync(item => item.Id == vendorId);
                Assert.Equal("Approved", vendor.Status);
                Assert.Equal("Rejected", vendor.VerificationStatus);
            }
            using (var replacement = await UploadDocumentAsync(client, "BankConfirmation", "%PDF-1.4\ncorrected"))
                Assert.Equal(HttpStatusCode.OK, replacement.StatusCode);
            await using (var scope = factory.Services.CreateAsyncScope())
            {
                Assert.Equal(VendorReviewResult.Success, await scope.ServiceProvider.GetRequiredService<IVendorOnboardingService>()
                    .ReviewDocumentAsync(Guid.NewGuid(), vendorId!.Value, bankDocumentId, true, null, CancellationToken.None));
                var vendor = await scope.ServiceProvider.GetRequiredService<ShopZaDbContext>().Vendors
                    .AsNoTracking().SingleAsync(item => item.Id == vendorId);
                Assert.Equal("Approved", vendor.Status);
                Assert.Equal("Verified", vendor.VerificationStatus);
            }

            using var otherClient = Client(factory);
            await SetCsrfAsync(otherClient);
            using var otherLogin = await otherClient.PostAsJsonAsync("/api/v1/vendors/auth/login",
                new LoginRequest(otherApplicant.Email!, Password));
            Assert.Equal(HttpStatusCode.NoContent, otherLogin.StatusCode);
            using var privateDocument = await otherClient.GetAsync($"/api/v1/vendors/me/documents/{documentId}");
            Assert.Equal(HttpStatusCode.NotFound, privateDocument.StatusCode);

            var store = new
            {
                name = "Second Store",
                address = "10 Example Street",
                city = "Johannesburg",
                province = "Gauteng",
                postalCode = "2001",
                phoneNumber = "+27115550101",
                mainCategory = "Food",
                collectionEnabled = true,
                operatingHours = new Dictionary<string, object>
                {
                    ["Monday"] = new { closed = false, opensAt = "09:00", closesAt = "17:00" }
                },
                serviceAreas = new[]
                {
                    new { areaType = "Province", areaValue = "Gauteng" },
                    new { areaType = "RadiusKm", areaValue = "10" }
                }
            };
            using var invalidRadius = await client.PostAsJsonAsync("/api/v1/vendors/me/stores", new
            {
                name = "Invalid Radius Store",
                address = "10 Example Street",
                city = "Johannesburg",
                province = "Gauteng",
                postalCode = "2001",
                phoneNumber = "+27115550101",
                mainCategory = "Food",
                collectionEnabled = true,
                operatingHours = new Dictionary<string, object>(),
                serviceAreas = new[] { new { areaType = "RadiusKm", areaValue = "0" } }
            });
            Assert.Equal(HttpStatusCode.BadRequest, invalidRadius.StatusCode);
            using var createStore = await client.PostAsJsonAsync("/api/v1/vendors/me/stores", store);
            Assert.Equal(HttpStatusCode.Accepted, createStore.StatusCode);
            using var adminClient = Client(factory);
            using var unauthorizedAdmin = await adminClient.GetAsync("/api/v1/admin/vendors");
            Assert.Equal(HttpStatusCode.Unauthorized, unauthorizedAdmin.StatusCode);

            await using (var scope = factory.Services.CreateAsyncScope())
            {
                var db = scope.ServiceProvider.GetRequiredService<ShopZaDbContext>();
                await db.UploadRateLimits.Where(limit => limit.UserId == applicant.Id)
                    .ExecuteUpdateAsync(setters => setters
                        .SetProperty(limit => limit.Attempts, 30)
                        .SetProperty(limit => limit.WindowStart, DateTimeOffset.UtcNow));
            }
            using var limitedDocument = await UploadDocumentAsync(client, "BankConfirmation", "%PDF-1.4\nproof");
            Assert.Equal(HttpStatusCode.TooManyRequests, limitedDocument.StatusCode);
            using var imageForm = new MultipartFormDataContent();
            imageForm.Add(new ByteArrayContent([1]), "file", "image.png");
            using var limitedImage = await client.PostAsync($"/api/v1/vendors/me/products/{Guid.NewGuid()}/images", imageForm);
            Assert.Equal(HttpStatusCode.TooManyRequests, limitedImage.StatusCode);
        }
        finally
        {
            await using var scope = factory.Services.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<ShopZaDbContext>();
            var users = scope.ServiceProvider.GetRequiredService<UserManager<ShopZaUser>>();
            if (vendorId is { } id)
            {
                await db.Vendors.Where(vendor => vendor.Id == id).ExecuteDeleteAsync();
            }
            var storedApplicant = await users.FindByIdAsync(applicant.Id.ToString());
            if (storedApplicant is not null) Assert.True((await users.DeleteAsync(storedApplicant)).Succeeded);
            var storedOther = await users.FindByIdAsync(otherApplicant.Id.ToString());
            if (storedOther is not null) Assert.True((await users.DeleteAsync(storedOther)).Succeeded);
            var storedStaff = await users.FindByIdAsync(staff.Id.ToString());
            if (storedStaff is not null) Assert.True((await users.DeleteAsync(storedStaff)).Succeeded);
            if (Directory.Exists(storagePath)) Directory.Delete(storagePath, recursive: true);
        }
    }

    [PostgreSqlFact]
    public async Task UploadRateLimitIsAtomicAcrossScopesAndResetsPerAccount()
    {
        using var factory = new ShopZaApiFactory(Environment.GetEnvironmentVariable("SHOPZA_TEST_CONNECTION")!);
        ShopZaUser first;
        ShopZaUser second;
        await using (var scope = factory.Services.CreateAsyncScope())
        {
            await scope.ServiceProvider.GetRequiredService<ShopZaDbContext>().Database.MigrateAsync();
            var users = scope.ServiceProvider.GetRequiredService<UserManager<ShopZaUser>>();
            first = await CreateApplicantAsync(users);
            second = await CreateApplicantAsync(users);
        }

        try
        {
            var attempts = await Task.WhenAll(Enumerable.Range(0, 40).Select(async _ =>
            {
                await using var scope = factory.Services.CreateAsyncScope();
                return await scope.ServiceProvider.GetRequiredService<UploadRateLimiter>()
                    .AcquireAsync(first.Id, CancellationToken.None);
            }));
            Assert.Equal(30, attempts.Count(acquired => acquired));
            await using var scope = factory.Services.CreateAsyncScope();
            var limiter = scope.ServiceProvider.GetRequiredService<UploadRateLimiter>();
            Assert.True(await limiter.AcquireAsync(second.Id, CancellationToken.None));
            Assert.False(await limiter.AcquireAsync(first.Id, CancellationToken.None));
            var db = scope.ServiceProvider.GetRequiredService<ShopZaDbContext>();
            await db.UploadRateLimits.Where(limit => limit.UserId == first.Id)
                .ExecuteUpdateAsync(setters => setters.SetProperty(limit => limit.WindowStart,
                    DateTimeOffset.UtcNow.AddMinutes(-2)));
            Assert.True(await limiter.AcquireAsync(first.Id, CancellationToken.None));
        }

        finally
        {
            await using var scope = factory.Services.CreateAsyncScope();
            var users = scope.ServiceProvider.GetRequiredService<UserManager<ShopZaUser>>();
            Assert.True((await users.DeleteAsync(first)).Succeeded);
            Assert.True((await users.DeleteAsync(second)).Succeeded);
        }
    }

    private static async Task<ShopZaUser> CreateApplicantAsync(UserManager<ShopZaUser> users)
    {
        var email = $"vendor-onboarding-{Guid.NewGuid():N}@example.test";
        var user = new ShopZaUser
        {
            UserName = email,
            Email = email,
            EmailConfirmed = true,
            Status = "Active",
            FirstName = "Test",
            LastName = "Applicant",
            CreatedAt = DateTimeOffset.UtcNow,
            UpdatedAt = DateTimeOffset.UtcNow
        };
        Assert.True((await users.CreateAsync(user, Password)).Succeeded);
        Assert.True((await users.AddToRoleAsync(user, "VendorApplicant")).Succeeded);
        return user;
    }

    private static HttpClient Client(WebApplicationFactory<Program> factory) =>
        factory.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost") });

    private static async Task SetCsrfAsync(HttpClient client)
    {
        using var response = await client.GetAsync("/api/v1/vendors/auth/antiforgery");
        response.EnsureSuccessStatusCode();
        using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        client.DefaultRequestHeaders.Remove("X-CSRF-TOKEN");
        client.DefaultRequestHeaders.Add("X-CSRF-TOKEN", body.RootElement.GetProperty("token").GetString());
    }

    private static async Task<HttpResponseMessage> UploadDocumentAsync(
        HttpClient client, string documentType, string contents)
    {
        using var form = new MultipartFormDataContent();
        form.Add(new StringContent(documentType), "documentType");
        var file = new ByteArrayContent(System.Text.Encoding.UTF8.GetBytes(contents));
        file.Headers.ContentType = new MediaTypeHeaderValue("application/pdf");
        form.Add(file, "file", $"{documentType}.pdf");
        return await client.PostAsync("/api/v1/vendors/me/documents", form);
    }
}
