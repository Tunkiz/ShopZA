using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using ShopZa.Api.Identity;
using ShopZa.Application.Identity;
using ShopZa.Infrastructure.Identity;
using ShopZa.Infrastructure.Persistence;

namespace ShopZa.IntegrationTests;

[Collection("PostgreSql")]
public sealed class VendorPasswordResetTests
{
    [PostgreSqlTheory]
    [InlineData(false, "Vendor")]
    [InlineData(true, "VendorStaff")]
    public async Task RecoveryIsPrivateSingleUseAndRevokesSessions(bool customer, string role)
    {
        var sender = new CapturingSender();
        using var root = new ShopZaApiFactory(Environment.GetEnvironmentVariable("SHOPZA_TEST_CONNECTION")!);
        using var factory = root.WithWebHostBuilder(builder =>
        {
            builder.ConfigureAppConfiguration((_, configuration) => configuration.AddInMemoryCollection(
                new Dictionary<string, string?>
                {
                    ["VendorAuthentication:Mode"] = "PasswordOnly",
                    ["VendorPasswordReset:Enabled"] = "true",
                    ["VendorPasswordReset:VendorOrigin"] = "https://vendor.example.test"
                }));
            builder.ConfigureServices(services =>
            {
                services.RemoveAll<IPasswordResetEmailSender>();
                services.AddSingleton<IPasswordResetEmailSender>(sender);
            });
        });
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<ShopZaDbContext>();
        await db.Database.MigrateAsync();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<ShopZaUser>>();
        var user = NewUser();
        var ineligible = NewUser();
        ineligible.TwoFactorEnabled = true;
        Assert.True((await users.CreateAsync(user, "ValidPass1!")).Succeeded);
        Assert.True((await users.AddToRoleAsync(user, role)).Succeeded);
        if (customer) Assert.True((await users.AddToRoleAsync(user, "Customer")).Succeeded);
        Assert.True((await users.CreateAsync(ineligible, "ValidPass1!")).Succeeded);
        Assert.True((await users.AddToRoleAsync(ineligible, "Vendor")).Succeeded);
        var cookies = new List<(string Scheme, string Value)>();
        try
        {
            using var client = factory.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost") });
            using var noCsrf = await client.PostAsJsonAsync("/api/v1/vendors/auth/forgot-password", new { email = user.Email });
            Assert.Equal(HttpStatusCode.BadRequest, noCsrf.StatusCode);
            await SetCsrfAsync(client);
            using var login = await client.PostAsJsonAsync("/api/v1/vendors/auth/login",
                new { email = user.Email, password = "ValidPass1!" });
            Assert.Equal(HttpStatusCode.NoContent, login.StatusCode);
            cookies.Add((VendorAuthenticationService.SessionScheme, Cookie(login, "__Host-ShopZa.VendorSession=")));
            if (customer)
            {
                await SetCsrfAsync(client, customer: true);
                using var customerLogin = await client.PostAsJsonAsync("/api/v1/auth/login",
                    new { email = user.Email, password = "ValidPass1!" });
                Assert.Equal(HttpStatusCode.NoContent, customerLogin.StatusCode);
                cookies.Add((IdentityConstants.ApplicationScheme, Cookie(customerLogin, "__Host-ShopZa.Session=")));
            }
            await SetCsrfAsync(client);
            using var known = await client.PostAsJsonAsync("/api/v1/vendors/auth/forgot-password", new { email = user.Email });
            using var unknown = await client.PostAsJsonAsync("/api/v1/vendors/auth/forgot-password", new { email = NewUser().Email });
            using var mfa = await client.PostAsJsonAsync("/api/v1/vendors/auth/forgot-password", new { email = ineligible.Email });
            Assert.Equal(HttpStatusCode.Accepted, known.StatusCode);
            Assert.Equal(await known.Content.ReadAsStringAsync(), await unknown.Content.ReadAsStringAsync());
            Assert.Equal(await known.Content.ReadAsStringAsync(), await mfa.Content.ReadAsStringAsync());
            Assert.False(await db.OutboxMessages.AnyAsync(message => message.Type == PasswordResetService.VendorMessageType &&
                EF.Functions.JsonContains(message.Payload, JsonSerializer.Serialize(new { UserId = ineligible.Id }))));

            var link = new Uri(await sender.Link.Task.WaitAsync(TimeSpan.FromSeconds(35)));
            Assert.Equal("https://vendor.example.test", link.GetLeftPart(UriPartial.Authority));
            Assert.Equal("/reset-password", link.AbsolutePath);
            Assert.Empty(link.Query);
            var parts = QueryHelpers.ParseQuery("?" + link.Fragment[1..]);
            Assert.Equal(user.Id.ToString("N"), parts["id"].ToString());
            var token = parts["token"].ToString();
            var linkUserId = parts["id"].ToString();
            using var weak = await client.PostAsJsonAsync("/api/v1/vendors/auth/reset-password",
                new { userId = linkUserId, token, password = "password" });
            Assert.Equal(HttpStatusCode.UnprocessableEntity, weak.StatusCode);
            using var reset = await client.PostAsJsonAsync("/api/v1/vendors/auth/reset-password",
                new { userId = linkUserId, token, password = "ChangedPass1!" });
            Assert.Equal(HttpStatusCode.NoContent, reset.StatusCode);
            Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/v1/vendors/auth/session")).StatusCode);
            if (customer)
                Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/v1/auth/session")).StatusCode);
            await SetCsrfAsync(client);
            using var replay = await client.PostAsJsonAsync("/api/v1/vendors/auth/reset-password",
                new { userId = linkUserId, token, password = "ChangedAgain1!" });
            Assert.Equal(HttpStatusCode.BadRequest, replay.StatusCode);
            Assert.Contains("Invalid or expired reset link", await replay.Content.ReadAsStringAsync());
            await SetCsrfAsync(client);
            using var newLogin = await client.PostAsJsonAsync("/api/v1/vendors/auth/login",
                new { email = user.Email, password = "ChangedPass1!" });
            Assert.Equal(HttpStatusCode.NoContent, newLogin.StatusCode);
            cookies.Add((VendorAuthenticationService.SessionScheme, Cookie(newLogin, "__Host-ShopZa.VendorSession=")));
        }
        finally
        {
            var options = factory.Services.GetRequiredService<IOptionsMonitor<CookieAuthenticationOptions>>();
            foreach (var (scheme, cookie) in cookies)
            {
                var ticket = options.Get(scheme).TicketDataFormat.Unprotect(cookie[(cookie.IndexOf('=') + 1)..]);
                var key = ticket?.Principal.FindFirst("Microsoft.AspNetCore.Authentication.Cookies-SessionId")?.Value;
                if (key is not null) await options.Get(scheme).SessionStore!.RemoveAsync(key);
            }
            await db.OutboxMessages.Where(message => message.Type == PasswordResetService.VendorMessageType &&
                (EF.Functions.JsonContains(message.Payload, JsonSerializer.Serialize(new { UserId = user.Id })) ||
                 EF.Functions.JsonContains(message.Payload, JsonSerializer.Serialize(new { UserId = ineligible.Id })))).ExecuteDeleteAsync();
            db.ChangeTracker.Clear();
            foreach (var id in new[] { user.Id, ineligible.Id })
            {
                var stored = await users.FindByIdAsync(id.ToString());
                if (stored is not null) Assert.True((await users.DeleteAsync(stored)).Succeeded);
            }
        }
    }

    [PostgreSqlFact]
    public async Task RecoveryIsDisabledByDefault()
    {
        using var root = new ShopZaApiFactory(Environment.GetEnvironmentVariable("SHOPZA_TEST_CONNECTION")!);
        using var factory = root.WithWebHostBuilder(builder => builder.ConfigureAppConfiguration((_, configuration) =>
            configuration.AddInMemoryCollection(new Dictionary<string, string?> { ["VendorAuthentication:Mode"] = "PasswordOnly" })));
        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost") });
        await SetCsrfAsync(client);
        using var response = await client.PostAsJsonAsync("/api/v1/vendors/auth/forgot-password", new { email = "vendor@example.test" });
        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
    }

    [PostgreSqlFact]
    public async Task RecoveryIsUnavailableWhenVendorSignInIsDisabled()
    {
        using var root = new ShopZaApiFactory(Environment.GetEnvironmentVariable("SHOPZA_TEST_CONNECTION")!);
        using var factory = root.WithWebHostBuilder(builder => builder.ConfigureAppConfiguration((_, configuration) =>
            configuration.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["VendorPasswordReset:Enabled"] = "true",
                ["VendorPasswordReset:VendorOrigin"] = "https://vendor.example.test"
            })));
        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost") });
        await SetCsrfAsync(client);
        using var response = await client.PostAsJsonAsync("/api/v1/vendors/auth/forgot-password", new { email = "vendor@example.test" });
        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
    }

    [PostgreSqlFact]
    public async Task RecoveryRejectsPrivilegedUnverifiedMfaAndPasswordlessAccounts()
    {
        using var factory = new ShopZaApiFactory(Environment.GetEnvironmentVariable("SHOPZA_TEST_CONNECTION")!);
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<ShopZaDbContext>();
        await db.Database.MigrateAsync();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<ShopZaUser>>();
        var user = NewUser();
        Assert.True((await users.CreateAsync(user, "ValidPass1!")).Succeeded);
        Assert.True((await users.AddToRoleAsync(user, "Vendor")).Succeeded);
        try
        {
            Assert.True(await PasswordResetService.IsVendorEligibleAsync(users, user));
            Assert.True((await users.RemoveFromRoleAsync(user, "Vendor")).Succeeded);
            Assert.True((await users.AddToRoleAsync(user, "Customer")).Succeeded);
            Assert.False(await PasswordResetService.IsVendorEligibleAsync(users, user));
            Assert.True((await users.AddToRoleAsync(user, "Vendor")).Succeeded);
            Assert.True((await users.AddToRoleAsync(user, "Administrator")).Succeeded);
            Assert.False(await PasswordResetService.IsVendorEligibleAsync(users, user));
            Assert.True((await users.RemoveFromRoleAsync(user, "Administrator")).Succeeded);
            user.EmailConfirmed = false;
            Assert.False(await PasswordResetService.IsVendorEligibleAsync(users, user));
            user.EmailConfirmed = true;
            user.Status = "Disabled";
            Assert.False(await PasswordResetService.IsVendorEligibleAsync(users, user));
            user.Status = "Active";
            user.TwoFactorEnabled = true;
            Assert.False(await PasswordResetService.IsVendorEligibleAsync(users, user));
            user.TwoFactorEnabled = false;
            user.PasswordHash = null;
            Assert.False(await PasswordResetService.IsVendorEligibleAsync(users, user));
        }
        finally
        {
            Assert.True((await users.DeleteAsync(user)).Succeeded);
        }
    }

    [Fact]
    public void EnabledRecoveryRequiresAnApprovedHttpsOrigin()
    {
        var environment = new TestEnvironment { EnvironmentName = "Production" };
        foreach (var origin in new[] { "", "http://vendor.example.test", "https://vendor.example.test/path",
                     "https://user@vendor.example.test", "https://vendor.example.test/?token=secret" })
        {
            var configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["VendorPasswordReset:Enabled"] = "true",
                ["VendorPasswordReset:VendorOrigin"] = origin
            }).Build();
            Assert.Throws<InvalidOperationException>(() => { VendorPasswordResetSettings.FromConfiguration(configuration, environment); });
        }
    }

    private static ShopZaUser NewUser() => new()
    {
        UserName = $"vendor-reset-{Guid.NewGuid():N}@example.test",
        Email = $"vendor-reset-{Guid.NewGuid():N}@example.test",
        EmailConfirmed = true, FirstName = "Test", LastName = "Vendor", Status = "Active",
        CreatedAt = DateTimeOffset.UtcNow, UpdatedAt = DateTimeOffset.UtcNow
    };

    private static string Cookie(HttpResponseMessage response, string name) =>
        Assert.Single(response.Headers.GetValues("Set-Cookie"), value => value.StartsWith(name, StringComparison.Ordinal)).Split(';')[0];

    private static async Task SetCsrfAsync(HttpClient client, bool customer = false)
    {
        using var response = await client.GetAsync(customer ? "/api/v1/auth/antiforgery" : "/api/v1/vendors/auth/antiforgery");
        response.EnsureSuccessStatusCode();
        using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        client.DefaultRequestHeaders.Remove("X-CSRF-TOKEN");
        client.DefaultRequestHeaders.Add("X-CSRF-TOKEN", body.RootElement.GetProperty("token").GetString());
    }

    private sealed class CapturingSender : IPasswordResetEmailSender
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
