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

namespace ShopZa.IntegrationTests;

[Collection("PostgreSql")]
public sealed class VendorOnboardingTests
{
    private const string Password = "ValidPass1!";

    [PostgreSqlFact]
    public async Task ApplicantCanSubmitPrivatelyAndAdminApprovalEnablesStoreManagement()
    {
        var storagePath = Path.Combine(Path.GetTempPath(), $"shopza-vendor-documents-{Guid.NewGuid():N}");
        using var root = new ShopZaApiFactory(Environment.GetEnvironmentVariable("SHOPZA_TEST_CONNECTION")!);
        using var factory = root.WithWebHostBuilder(builder => builder.ConfigureAppConfiguration((_, configuration) =>
            configuration.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["VendorAuthentication:Mode"] = "PasswordOnly",
                ["VendorOnboarding:AgreementVersion"] = "agreement-v1",
                ["VendorDocuments:StoragePath"] = storagePath
            })));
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
        Guid? otherVendorId = null;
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
                documentId = uploadJson.RootElement.GetProperty("id").GetGuid();
            }
            using (var invalid = await UploadDocumentAsync(client, "BankConfirmation", "not a pdf"))
                Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);

            await using (var scope = factory.Services.CreateAsyncScope())
            {
                var db = scope.ServiceProvider.GetRequiredService<ShopZaDbContext>();
                otherVendorId = Guid.NewGuid();
                db.Vendors.Add(new Vendor
                {
                    Id = otherVendorId.Value,
                    BusinessName = "Other Test Vendor",
                    TradingName = "Other Test Vendor",
                    RegistrationNumber = $"OTHER-{otherVendorId:N}",
                    BusinessType = "Company",
                    ContactPerson = "Other Owner",
                    Email = otherApplicant.Email!,
                    PhoneNumber = "+27115550102",
                    City = "Johannesburg",
                    Province = "Gauteng",
                    Status = "Approved",
                    VerificationStatus = "Verified",
                    AgreementVersion = "v1",
                    CreatedAt = DateTimeOffset.UtcNow,
                    UpdatedAt = DateTimeOffset.UtcNow
                });
                db.VendorUsers.Add(new VendorUser
                {
                    Id = Guid.NewGuid(),
                    VendorId = otherVendorId.Value,
                    UserId = otherApplicant.Id,
                    Role = "Owner",
                    Status = "Active"
                });
                db.VendorUsers.Add(new VendorUser
                {
                    Id = Guid.NewGuid(),
                    VendorId = vendorId.Value,
                    UserId = staff.Id,
                    Role = "Staff",
                    Status = "Active"
                });
                await db.SaveChangesAsync();
                var onboarding = scope.ServiceProvider.GetRequiredService<IVendorOnboardingService>();
                var ownerDocument = await onboarding.OpenDocumentAsync(
                    applicant.Id, null, documentId, CancellationToken.None);
                Assert.NotNull(ownerDocument);
                await ownerDocument.Content.DisposeAsync();
                Assert.Null(await onboarding.OpenDocumentAsync(staff.Id, null, documentId, CancellationToken.None));
                Assert.Null(await onboarding.OpenDocumentAsync(otherApplicant.Id, null, documentId, CancellationToken.None));
                Assert.Null(await onboarding.OpenDocumentAsync(null, null, documentId, CancellationToken.None));
            }

            using var submit = await client.PostAsJsonAsync("/api/v1/vendors/me/submit",
                new { agreementVersion = "agreement-v1" });
            Assert.Equal(HttpStatusCode.NoContent, submit.StatusCode);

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

            using var otherClient = Client(factory);
            await SetCsrfAsync(otherClient);
            using var otherLogin = await otherClient.PostAsJsonAsync("/api/v1/vendors/auth/login",
                new LoginRequest(otherApplicant.Email!, Password));
            Assert.Equal(HttpStatusCode.NoContent, otherLogin.StatusCode);
            await SetCsrfAsync(otherClient);
            using var otherApplication = await otherClient.GetAsync("/api/v1/vendors/me");
            Assert.Equal(HttpStatusCode.OK, otherApplication.StatusCode);
            using var otherApplicationJson = JsonDocument.Parse(await otherApplication.Content.ReadAsStringAsync());
            Assert.Equal("Other Test Vendor", otherApplicationJson.RootElement.GetProperty("businessName").GetString());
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
            using var createStoreJson = JsonDocument.Parse(await createStore.Content.ReadAsStringAsync());
            var createdStoreId = createStoreJson.RootElement.GetProperty("id").GetGuid();
            using var foreignStoreUpdate = await otherClient.PutAsJsonAsync(
                $"/api/v1/vendors/me/stores/{createdStoreId}", store);
            Assert.Equal(HttpStatusCode.NotFound, foreignStoreUpdate.StatusCode);
            using var adminClient = Client(factory);
            using var unauthorizedAdmin = await adminClient.GetAsync("/api/v1/admin/vendors");
            Assert.Equal(HttpStatusCode.Unauthorized, unauthorizedAdmin.StatusCode);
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
            if (otherVendorId is { } otherId)
                await db.Vendors.Where(vendor => vendor.Id == otherId).ExecuteDeleteAsync();
            var storedApplicant = await users.FindByIdAsync(applicant.Id.ToString());
            if (storedApplicant is not null) Assert.True((await users.DeleteAsync(storedApplicant)).Succeeded);
            var storedOther = await users.FindByIdAsync(otherApplicant.Id.ToString());
            if (storedOther is not null) Assert.True((await users.DeleteAsync(storedOther)).Succeeded);
            var storedStaff = await users.FindByIdAsync(staff.Id.ToString());
            if (storedStaff is not null) Assert.True((await users.DeleteAsync(storedStaff)).Succeeded);
            if (Directory.Exists(storagePath)) Directory.Delete(storagePath, recursive: true);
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
