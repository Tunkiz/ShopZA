using System.Net;
using System.Net.Http.Json;
using System.Buffers.Text;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;
using ShopZa.Api.Identity;
using ShopZa.Application.Identity;
using ShopZa.Infrastructure.Identity;
using ShopZa.Infrastructure.Persistence;

namespace ShopZa.IntegrationTests;

[Collection("PostgreSql")]
public sealed class VendorRegistrationTests
{
    [PostgreSqlFact]
    public async Task RegistrationIsPrivateAndVerificationCreatesOnlyAPendingRequest()
    {
        var sender = new CapturingSender();
        using var root = new ShopZaApiFactory(Environment.GetEnvironmentVariable("SHOPZA_TEST_CONNECTION")!);
        using var factory = Enabled(root, sender);
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<ShopZaDbContext>();
        await db.Database.MigrateAsync();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<ShopZaUser>>();
        var existing = NewCustomer();
        Assert.True((await users.CreateAsync(existing, "ValidPass1!")).Succeeded);
        Assert.True((await users.AddToRoleAsync(existing, "Customer")).Succeeded);
        var email = $"vendor-reg-{Guid.NewGuid():N}@example.test";
        Guid? createdId = null;
        try
        {
            using var client = Client(factory);
            using var options = await client.GetAsync("/api/v1/vendors/registration/options");
            Assert.Equal(HttpStatusCode.OK, options.StatusCode);
            using var optionsJson = JsonDocument.Parse(await options.Content.ReadAsStringAsync());
            Assert.Equal("https://legal.example.test/terms", optionsJson.RootElement.GetProperty("termsUrl").GetString());
            Assert.Equal("Terms and authority approved text", optionsJson.RootElement.GetProperty("consentText").GetString());
            using var noCsrf = await client.PostAsJsonAsync("/api/v1/vendors/registration", Request(email));
            Assert.Equal(HttpStatusCode.BadRequest, noCsrf.StatusCode);
            await SetCsrfAsync(client);
            using var stale = await client.PostAsJsonAsync("/api/v1/vendors/registration", Request(email, "old"));
            Assert.Equal(HttpStatusCode.Conflict, stale.StatusCode);
            using var rejected = await client.PostAsJsonAsync("/api/v1/vendors/registration", Request(email, accepted: false));
            Assert.Equal(HttpStatusCode.Conflict, rejected.StatusCode);
            using var changedText = await client.PostAsJsonAsync("/api/v1/vendors/registration", Request(email, consentText: "Other wording"));
            Assert.Equal(HttpStatusCode.Conflict, changedText.StatusCode);
            using var known = await client.PostAsJsonAsync("/api/v1/vendors/registration", Request(existing.Email!));
            using var created = await client.PostAsJsonAsync("/api/v1/vendors/registration", Request(email));
            Assert.Equal(HttpStatusCode.Accepted, created.StatusCode);
            Assert.Equal(created.StatusCode, known.StatusCode);
            Assert.Equal(await created.Content.ReadAsStringAsync(), await known.Content.ReadAsStringAsync());
            db.ChangeTracker.Clear();
            var user = (await users.FindByEmailAsync(email))!;
            createdId = user.Id;
            Assert.False(user.EmailConfirmed);
            Assert.True(await users.IsInRoleAsync(user, "Customer"));
            Assert.False(await users.IsInRoleAsync(user, "Vendor"));
            Assert.False(await db.VendorRoleRequests.AnyAsync(item => item.UserId == user.Id));
            Assert.False(await db.VendorRegistrations.AnyAsync(item => item.UserId == existing.Id));
            var consent = await db.VendorRegistrations.SingleAsync(item => item.UserId == user.Id);
            Assert.Equal("v1", consent.TermsVersion);
            Assert.Equal("p1", consent.PrivacyVersion);
            Assert.Equal("c1", consent.ConsentVersion);
            Assert.Equal("Terms and authority approved text", consent.ConsentText);

            using var customerResend = await client.PostAsJsonAsync("/api/v1/auth/resend-verification", new { email });
            Assert.Equal(HttpStatusCode.Accepted, customerResend.StatusCode);
            Assert.False(await db.OutboxMessages.AnyAsync(item => item.Type == RegistrationService.VerificationMessageType &&
                EF.Functions.JsonContains(item.Payload, JsonSerializer.Serialize(new { UserId = user.Id }))));

            var link = new Uri(await sender.Link.Task.WaitAsync(TimeSpan.FromSeconds(35)));
            Assert.Equal("https://vendor.example.test", link.GetLeftPart(UriPartial.Authority));
            Assert.Equal("/register/verify", link.AbsolutePath);
            Assert.Empty(link.Query);
            var parts = QueryHelpers.ParseQuery("?" + link.Fragment[1..]);
            Assert.Equal(user.Id.ToString("N"), parts["id"].ToString());
            var body = new { userId = parts["id"].ToString(), token = parts["token"].ToString() };
            using var customerVerification = await client.PostAsJsonAsync("/api/v1/auth/verify-email",
                new { userId = user.Id, token = parts["token"].ToString() });
            Assert.Equal(HttpStatusCode.BadRequest, customerVerification.StatusCode);
            using var noCsrfClient = Client(factory);
            using var noCsrfVerify = await noCsrfClient.PostAsJsonAsync("/api/v1/vendors/registration/verify", body);
            Assert.Equal(HttpStatusCode.BadRequest, noCsrfVerify.StatusCode);
            var attempts = await Task.WhenAll(Enumerable.Range(0, 2).Select(_ =>
                client.PostAsJsonAsync("/api/v1/vendors/registration/verify", body)));
            try
            {
                Assert.Single(attempts, response => response.StatusCode == HttpStatusCode.NoContent);
                Assert.Single(attempts, response => response.StatusCode == HttpStatusCode.BadRequest);
            }
            finally { foreach (var response in attempts) response.Dispose(); }
            db.ChangeTracker.Clear();
            user = (await users.FindByIdAsync(user.Id.ToString()))!;
            Assert.True(user.EmailConfirmed);
            Assert.False(await users.IsInRoleAsync(user, "Vendor"));
            Assert.True(await users.IsInRoleAsync(user, "VendorApplicant"));
            Assert.Equal("Pending", (await db.VendorRoleRequests.SingleAsync(item => item.UserId == user.Id)).Status);
        }
        finally
        {
            if (createdId is { } id)
            {
                await db.OutboxMessages.Where(item => item.Type == VendorRegistrationService.MessageType &&
                    EF.Functions.JsonContains(item.Payload, JsonSerializer.Serialize(new { UserId = id }))).ExecuteDeleteAsync();
                db.ChangeTracker.Clear();
                var stored = await users.FindByIdAsync(id.ToString());
                if (stored is not null) Assert.True((await users.DeleteAsync(stored)).Succeeded);
            }
            db.ChangeTracker.Clear();
            var original = await users.FindByIdAsync(existing.Id.ToString());
            if (original is not null) Assert.True((await users.DeleteAsync(original)).Succeeded);
        }
    }

    [PostgreSqlFact]
    public async Task RegistrationIsDisabledWithoutExplicitLegalPolicy()
    {
        using var factory = new ShopZaApiFactory(Environment.GetEnvironmentVariable("SHOPZA_TEST_CONNECTION")!);
        using var client = Client(factory);
        Assert.Equal(HttpStatusCode.ServiceUnavailable, (await client.GetAsync("/api/v1/vendors/registration/options")).StatusCode);
        await SetCsrfAsync(client);
        Assert.Equal(HttpStatusCode.ServiceUnavailable,
            (await client.PostAsJsonAsync("/api/v1/vendors/registration", Request("test@example.test"))).StatusCode);
    }

    [PostgreSqlFact]
    public async Task ResendsCoalesceAndExpiredLinksDoNotConfirmAccounts()
    {
        using var root = new ShopZaApiFactory(Environment.GetEnvironmentVariable("SHOPZA_TEST_CONNECTION")!);
        using var enabled = Enabled(root, new CapturingSender());
        using var factory = enabled.WithWebHostBuilder(builder => builder.ConfigureServices(services =>
        {
            var worker = services.Single(item => item.ImplementationType == typeof(VendorRegistrationOutboxWorker));
            services.Remove(worker);
            services.PostConfigure<VendorRegistrationTokenOptions>(options => options.TokenLifespan = TimeSpan.FromMilliseconds(50));
        }));
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<ShopZaDbContext>();
        await db.Database.MigrateAsync();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<ShopZaUser>>();
        var email = $"vendor-expired-{Guid.NewGuid():N}@example.test";
        Guid? userId = null;
        try
        {
            using var client = Client(factory);
            await SetCsrfAsync(client);
            Assert.Equal(HttpStatusCode.Accepted, (await client.PostAsJsonAsync("/api/v1/vendors/registration", Request(email))).StatusCode);
            var user = (await users.FindByEmailAsync(email))!;
            userId = user.Id;
            Assert.Equal(HttpStatusCode.Accepted, (await client.PostAsJsonAsync("/api/v1/vendors/registration/resend", new { email })).StatusCode);
            Assert.Equal(HttpStatusCode.Accepted, (await client.PostAsJsonAsync("/api/v1/vendors/registration/resend", new { email })).StatusCode);
            var lookup = JsonSerializer.Serialize(new { UserId = user.Id });
            var message = await db.OutboxMessages.SingleAsync(item => item.Type == VendorRegistrationService.MessageType &&
                item.ProcessedAt == null && EF.Functions.JsonContains(item.Payload, lookup));
            var payload = JsonSerializer.Deserialize<VendorRegistrationMessage>(message.Payload)!;
            var protection = scope.ServiceProvider.GetRequiredService<IDataProtectionProvider>();
            var token = protection.CreateProtector(VendorRegistrationService.ProtectionPurpose).Unprotect(payload.ProtectedToken);
            await Task.Delay(150);
            var encoded = Base64Url.EncodeToString(Encoding.UTF8.GetBytes(token));
            using var expired = await client.PostAsJsonAsync("/api/v1/vendors/registration/verify",
                new { userId = user.Id.ToString("N"), token = encoded });
            Assert.Equal(HttpStatusCode.BadRequest, expired.StatusCode);
            db.ChangeTracker.Clear();
            Assert.False((await users.FindByIdAsync(user.Id.ToString()))!.EmailConfirmed);
            Assert.False(await db.VendorRoleRequests.AnyAsync(item => item.UserId == user.Id));
        }
        finally
        {
            if (userId is { } id)
            {
                await db.OutboxMessages.Where(item => item.Type == VendorRegistrationService.MessageType &&
                    EF.Functions.JsonContains(item.Payload, JsonSerializer.Serialize(new { UserId = id }))).ExecuteDeleteAsync();
                db.ChangeTracker.Clear();
                var stored = await users.FindByIdAsync(id.ToString());
                if (stored is not null) Assert.True((await users.DeleteAsync(stored)).Succeeded);
            }
        }
    }

    [Fact]
    public void EnabledRegistrationRequiresApprovedLegalDetailsAndSecureOrigins()
    {
        var environment = new TestEnvironment { EnvironmentName = "Production" };
        var values = new Dictionary<string, string?>
        {
            ["VendorRegistration:Enabled"] = "true", ["VendorRegistration:VendorOrigin"] = "https://vendor.example.test",
            ["VendorRegistration:TermsUrl"] = "https://legal.example.test/terms", ["VendorRegistration:TermsVersion"] = "v1",
            ["VendorRegistration:PrivacyUrl"] = "https://legal.example.test/privacy", ["VendorRegistration:PrivacyVersion"] = "p1",
            ["VendorRegistration:ConsentText"] = "Approved text", ["VendorRegistration:ConsentVersion"] = "c1",
            ["VendorRegistration:VerificationLifetimeMinutes"] = "60"
        };
        Assert.NotNull(VendorRegistrationSettings.FromConfiguration(new ConfigurationBuilder().AddInMemoryCollection(values).Build(), environment).Policy);
        foreach (var (key, badValue) in new[]
        {
            ("VendorRegistration:VendorOrigin", "http://vendor.example.test"),
            ("VendorRegistration:TermsUrl", "javascript:alert(1)"),
            ("VendorRegistration:PrivacyUrl", "https://user@legal.example.test/privacy"),
            ("VendorRegistration:ConsentText", ""),
            ("VendorRegistration:TermsVersion", ""),
            ("VendorRegistration:VerificationLifetimeMinutes", "0")
        })
        {
            var invalid = new Dictionary<string, string?>(values) { [key] = badValue };
            Assert.Throws<InvalidOperationException>(() => {
                VendorRegistrationSettings.FromConfiguration(new ConfigurationBuilder().AddInMemoryCollection(invalid).Build(), environment);
            });
        }
    }

    private static WebApplicationFactory<Program> Enabled(ShopZaApiFactory root, CapturingSender sender) =>
        root.WithWebHostBuilder(builder =>
        {
            builder.ConfigureAppConfiguration((_, configuration) => configuration.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["VendorRegistration:Enabled"] = "true",
                ["VendorRegistration:VendorOrigin"] = "https://vendor.example.test",
                ["VendorRegistration:TermsUrl"] = "https://legal.example.test/terms",
                ["VendorRegistration:TermsVersion"] = "v1",
                ["VendorRegistration:PrivacyUrl"] = "https://legal.example.test/privacy",
                ["VendorRegistration:PrivacyVersion"] = "p1",
                ["VendorRegistration:ConsentText"] = "Terms and authority approved text",
                ["VendorRegistration:ConsentVersion"] = "c1",
                ["VendorRegistration:VerificationLifetimeMinutes"] = "60"
            }));
            builder.ConfigureServices(services =>
            {
                services.RemoveAll<IVendorRegistrationEmailSender>();
                services.AddSingleton<IVendorRegistrationEmailSender>(sender);
            });
        });

    private static object Request(string email, string termsVersion = "v1", bool accepted = true,
        string consentText = "Terms and authority approved text") => new
    {
        firstName = "Test", lastName = "Seller", email, phoneNumber = "+27820000000",
        password = "ValidPass1!", accepted, termsUrl = "https://legal.example.test/terms", termsVersion,
        privacyUrl = "https://legal.example.test/privacy", privacyVersion = "p1",
        consentText, consentVersion = "c1"
    };

    private static ShopZaUser NewCustomer()
    {
        var email = $"existing-{Guid.NewGuid():N}@example.test";
        return new ShopZaUser
        {
            UserName = email, Email = email, EmailConfirmed = true, Status = "Active", FirstName = "Test",
            LastName = "Customer", CreatedAt = DateTimeOffset.UtcNow, UpdatedAt = DateTimeOffset.UtcNow
        };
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

    private sealed class CapturingSender : IVendorRegistrationEmailSender
    {
        public TaskCompletionSource<string> Link { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public Task SendAsync(string email, string link, CancellationToken cancellationToken)
        {
            Link.TrySetResult(link);
            return Task.CompletedTask;
        }
    }

    private sealed class TestEnvironment : IHostEnvironment
    {
        public string EnvironmentName { get; set; } = "";
        public string ApplicationName { get; set; } = "";
        public string ContentRootPath { get; set; } = "";
        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
    }
}
