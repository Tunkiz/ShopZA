using System.Net;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text.Json;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using ShopZa.Api.Identity;
using ShopZa.Application.Identity;
using ShopZa.Contracts.Identity;
using ShopZa.Infrastructure.Identity;
using ShopZa.Infrastructure.Persistence;

namespace ShopZa.IntegrationTests;

[Collection("PostgreSql")]
public sealed class VendorAuthenticationTests
{
    private const string Password = "ValidPass1!";

    [PostgreSqlFact]
    public async Task VendorSignInIsDisabledUnlessPasswordOnlyModeIsExplicitlyConfigured()
    {
        using var factory = new ShopZaApiFactory(Environment.GetEnvironmentVariable("SHOPZA_TEST_CONNECTION")!);
        await using (var scope = factory.Services.CreateAsyncScope())
            await scope.ServiceProvider.GetRequiredService<ShopZaDbContext>().Database.MigrateAsync();
        using var client = Client(factory);
        await SetCsrfAsync(client);
        using var response = await client.PostAsJsonAsync("/api/v1/vendors/auth/login", new LoginRequest("test@example.test", Password));
        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
        Assert.Empty(response.Headers.TryGetValues("Set-Cookie", out var cookies)
            ? cookies.Where(value => value.StartsWith("__Host-ShopZa.VendorSession=", StringComparison.Ordinal))
            : []);
    }

    [Fact]
    public void InvalidVendorModeIsRejected()
    {
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["VendorAuthentication:Mode"] = "Mfa"
        }).Build();
        Assert.Throws<InvalidOperationException>(() => VendorAuthenticationSettings.FromConfiguration(configuration));
    }

    [PostgreSqlTheory]
    [InlineData("Vendor")]
    [InlineData("VendorStaff")]
    public async Task VendorSessionIsIsolatedRevokedOnRoleRemovalAndSignOut(string role)
    {
        using var root = new ShopZaApiFactory(Environment.GetEnvironmentVariable("SHOPZA_TEST_CONNECTION")!);
        using var factory = Enabled(root);
        var user = await CreateUserAsync(factory, role);
        var cookies = new List<string>();
        try
        {
            using var client = Client(factory);
            Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/v1/vendors/auth/session")).StatusCode);
            Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsJsonAsync(
                "/api/v1/vendors/auth/login", new LoginRequest(user.Email!, Password))).StatusCode);
            await SetCsrfAsync(client);
            using var login = await client.PostAsJsonAsync("/api/v1/vendors/auth/login", new LoginRequest(user.Email!, Password));
            Assert.Equal(HttpStatusCode.NoContent, login.StatusCode);
            var header = Assert.Single(login.Headers.GetValues("Set-Cookie"),
                value => value.StartsWith("__Host-ShopZa.VendorSession=", StringComparison.Ordinal));
            Assert.Contains("secure", header, StringComparison.OrdinalIgnoreCase);
            Assert.Contains("httponly", header, StringComparison.OrdinalIgnoreCase);
            cookies.Add(header.Split(';')[0]);
            Assert.Equal(HttpStatusCode.NoContent, (await client.GetAsync("/api/v1/vendors/auth/session")).StatusCode);
            Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/v1/auth/session")).StatusCode);
            Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/v1/admin/auth/session")).StatusCode);
            using (var disabled = root.WithWebHostBuilder(builder => builder.ConfigureAppConfiguration((_, config) =>
                config.AddInMemoryCollection(new Dictionary<string, string?> { ["VendorAuthentication:Mode"] = "Disabled" }))))
            using (var replayDisabled = Client(disabled, cookies[0]))
                Assert.Equal(HttpStatusCode.Unauthorized, (await replayDisabled.GetAsync("/api/v1/vendors/auth/session")).StatusCode);

            await using (var scope = factory.Services.CreateAsyncScope())
            {
                var users = scope.ServiceProvider.GetRequiredService<UserManager<ShopZaUser>>();
                var current = (await users.FindByIdAsync(user.Id.ToString()))!;
                Assert.True((await users.RemoveFromRoleAsync(current, role)).Succeeded);
            }
            Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/v1/vendors/auth/session")).StatusCode);

            await using (var scope = factory.Services.CreateAsyncScope())
            {
                var users = scope.ServiceProvider.GetRequiredService<UserManager<ShopZaUser>>();
                var current = (await users.FindByIdAsync(user.Id.ToString()))!;
                Assert.True((await users.AddToRoleAsync(current, role)).Succeeded);
            }
            await SetCsrfAsync(client);
            using var second = await client.PostAsJsonAsync("/api/v1/vendors/auth/login", new LoginRequest(user.Email!, Password));
            Assert.Equal(HttpStatusCode.NoContent, second.StatusCode);
            cookies.Add(Assert.Single(second.Headers.GetValues("Set-Cookie"),
                value => value.StartsWith("__Host-ShopZa.VendorSession=", StringComparison.Ordinal)).Split(';')[0]);
            client.DefaultRequestHeaders.Remove("X-CSRF-TOKEN");
            Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsync("/api/v1/vendors/auth/logout", null)).StatusCode);
            await SetCsrfAsync(client);
            Assert.Equal(HttpStatusCode.NoContent, (await client.PostAsync("/api/v1/vendors/auth/logout", null)).StatusCode);
            using var replay = Client(factory, cookies[^1]);
            Assert.Equal(HttpStatusCode.Unauthorized, (await replay.GetAsync("/api/v1/vendors/auth/session")).StatusCode);
        }
        finally
        {
            await CleanupAsync(factory, user.Id, cookies);
        }
    }

    [PostgreSqlFact]
    public async Task InvalidPasswordsTriggerIdentityLockout()
    {
        using var root = new ShopZaApiFactory(Environment.GetEnvironmentVariable("SHOPZA_TEST_CONNECTION")!);
        using var factory = Enabled(root);
        var user = await CreateUserAsync(factory, "Vendor");
        try
        {
            using var client = Client(factory);
            await SetCsrfAsync(client);
            for (var attempt = 0; attempt < 5; attempt++)
                Assert.Equal(HttpStatusCode.Unauthorized, (await client.PostAsJsonAsync(
                    "/api/v1/vendors/auth/login", new LoginRequest(user.Email!, "WrongPassword1!"))).StatusCode);
            await using var scope = factory.Services.CreateAsyncScope();
            var users = scope.ServiceProvider.GetRequiredService<UserManager<ShopZaUser>>();
            Assert.True(await users.IsLockedOutAsync((await users.FindByIdAsync(user.Id.ToString()))!));
        }
        finally
        {
            await CleanupAsync(factory, user.Id, []);
        }
    }

    [PostgreSqlFact]
    public async Task VendorLogoutDoesNotEndAnExistingCustomerSession()
    {
        using var root = new ShopZaApiFactory(Environment.GetEnvironmentVariable("SHOPZA_TEST_CONNECTION")!);
        using var factory = Enabled(root);
        var vendor = await CreateUserAsync(factory, "Vendor");
        var customer = await CreateUserAsync(factory, "Customer");
        var vendorCookies = new List<string>();
        string? customerCookie = null;
        try
        {
            using var client = Client(factory);
            await SetCsrfAsync(client);
            using var customerLogin = await client.PostAsJsonAsync("/api/v1/auth/login", new LoginRequest(customer.Email!, Password));
            Assert.Equal(HttpStatusCode.NoContent, customerLogin.StatusCode);
            customerCookie = Assert.Single(customerLogin.Headers.GetValues("Set-Cookie"),
                value => value.StartsWith("__Host-ShopZa.Session=", StringComparison.Ordinal)).Split(';')[0];
            await SetCsrfAsync(client);
            using var vendorLogin = await client.PostAsJsonAsync("/api/v1/vendors/auth/login", new LoginRequest(vendor.Email!, Password));
            Assert.Equal(HttpStatusCode.NoContent, vendorLogin.StatusCode);
            vendorCookies.Add(Assert.Single(vendorLogin.Headers.GetValues("Set-Cookie"),
                value => value.StartsWith("__Host-ShopZa.VendorSession=", StringComparison.Ordinal)).Split(';')[0]);
            Assert.Equal(HttpStatusCode.NoContent, (await client.GetAsync("/api/v1/auth/session")).StatusCode);
            Assert.Equal(HttpStatusCode.NoContent, (await client.GetAsync("/api/v1/vendors/auth/session")).StatusCode);
            await SetCsrfAsync(client);
            Assert.Equal(HttpStatusCode.NoContent, (await client.PostAsync("/api/v1/vendors/auth/logout", null)).StatusCode);
            Assert.Equal(HttpStatusCode.NoContent, (await client.GetAsync("/api/v1/auth/session")).StatusCode);
        }
        finally
        {
            await CleanupAsync(factory, vendor.Id, vendorCookies);
            if (customerCookie is not null)
            {
                var options = factory.Services.GetRequiredService<IOptionsMonitor<CookieAuthenticationOptions>>()
                    .Get(IdentityConstants.ApplicationScheme);
                var ticket = options.TicketDataFormat.Unprotect(customerCookie[(customerCookie.IndexOf('=') + 1)..]);
                var key = ticket?.Principal.FindFirst("Microsoft.AspNetCore.Authentication.Cookies-SessionId")?.Value;
                if (key is not null) await factory.Services.GetRequiredService<CustomerTicketStore>().RemoveAsync(key);
            }
            await CleanupAsync(factory, customer.Id, []);
        }
    }

    [PostgreSqlTheory]
    [InlineData("Vendor")]
    [InlineData("VendorStaff")]
    public async Task CustomerAndVendorRolesUseIsolatedSessionsAndSharedPassword(string vendorRole)
    {
        using var root = new ShopZaApiFactory(Environment.GetEnvironmentVariable("SHOPZA_TEST_CONNECTION")!);
        using var factory = Enabled(root);
        var user = await CreateUserAsync(factory, "Customer");
        var customerCookies = new List<string>();
        var vendorCookies = new List<string>();
        try
        {
            using var client = Client(factory);
            await SetCsrfAsync(client);
            using var login = await client.PostAsJsonAsync("/api/v1/auth/login", new LoginRequest(user.Email!, Password));
            Assert.Equal(HttpStatusCode.NoContent, login.StatusCode);
            customerCookies.Add(Assert.Single(login.Headers.GetValues("Set-Cookie"),
                value => value.StartsWith("__Host-ShopZa.Session=", StringComparison.Ordinal)).Split(';')[0]);
            await using (var scope = factory.Services.CreateAsyncScope())
            {
                var users = scope.ServiceProvider.GetRequiredService<UserManager<ShopZaUser>>();
                Assert.True((await users.AddToRoleAsync((await users.FindByIdAsync(user.Id.ToString()))!, vendorRole)).Succeeded);
            }
            Assert.Equal(HttpStatusCode.NoContent, (await client.GetAsync("/api/v1/auth/session")).StatusCode);
            Assert.Equal(["Customer"], await CustomerSessionRolesAsync(factory, customerCookies[0]));
            Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/v1/vendors/auth/session")).StatusCode);

            using var secondCustomer = Client(root);
            await SetCsrfAsync(secondCustomer);
            using var secondLogin = await secondCustomer.PostAsJsonAsync("/api/v1/auth/login", new LoginRequest(user.Email!, Password));
            Assert.Equal(HttpStatusCode.NoContent, secondLogin.StatusCode);
            customerCookies.Add(Assert.Single(secondLogin.Headers.GetValues("Set-Cookie"),
                value => value.StartsWith("__Host-ShopZa.Session=", StringComparison.Ordinal)).Split(';')[0]);
            Assert.Equal(["Customer"], await CustomerSessionRolesAsync(factory, customerCookies[^1]));
            Assert.Equal(HttpStatusCode.NoContent, (await secondCustomer.GetAsync("/api/v1/auth/session")).StatusCode);

            await SetCsrfAsync(client);
            using var vendorLogin = await client.PostAsJsonAsync("/api/v1/vendors/auth/login", new LoginRequest(user.Email!, Password));
            Assert.Equal(HttpStatusCode.NoContent, vendorLogin.StatusCode);
            vendorCookies.Add(Assert.Single(vendorLogin.Headers.GetValues("Set-Cookie"),
                value => value.StartsWith("__Host-ShopZa.VendorSession=", StringComparison.Ordinal)).Split(';')[0]);
            Assert.Equal(HttpStatusCode.NoContent, (await client.GetAsync("/api/v1/vendors/auth/session")).StatusCode);
            Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/api/v1/customers/profile")).StatusCode);

            await SetCsrfAsync(client);
            using var changed = await client.PostAsJsonAsync("/api/v1/auth/change-password",
                new { currentPassword = Password, newPassword = "ChangedPass1!" });
            Assert.Equal(HttpStatusCode.NoContent, changed.StatusCode);
            customerCookies.Add(Assert.Single(changed.Headers.GetValues("Set-Cookie"),
                value => value.StartsWith("__Host-ShopZa.Session=", StringComparison.Ordinal)).Split(';')[0]);
            Assert.Equal(["Customer"], await CustomerSessionRolesAsync(factory, customerCookies[^1]));
            Assert.Equal(HttpStatusCode.NoContent, (await client.GetAsync("/api/v1/auth/session")).StatusCode);
            Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/v1/vendors/auth/session")).StatusCode);
            Assert.Equal(HttpStatusCode.Unauthorized, (await secondCustomer.GetAsync("/api/v1/auth/session")).StatusCode);
            using var oldCustomer = Client(factory, customerCookies[0]);
            Assert.Equal(HttpStatusCode.Unauthorized, (await oldCustomer.GetAsync("/api/v1/auth/session")).StatusCode);

            await SetCsrfAsync(client);
            using var loginAgain = await client.PostAsJsonAsync("/api/v1/vendors/auth/login",
                new LoginRequest(user.Email!, "ChangedPass1!"));
            Assert.Equal(HttpStatusCode.NoContent, loginAgain.StatusCode);
            vendorCookies.Add(Assert.Single(loginAgain.Headers.GetValues("Set-Cookie"),
                value => value.StartsWith("__Host-ShopZa.VendorSession=", StringComparison.Ordinal)).Split(';')[0]);
            Assert.Equal(HttpStatusCode.NoContent, (await client.GetAsync("/api/v1/vendors/auth/session")).StatusCode);
        }
        finally
        {
            foreach (var cookie in customerCookies) await RemoveCustomerSessionAsync(factory, cookie);
            await CleanupAsync(factory, user.Id, vendorCookies);
        }
    }

    [PostgreSqlFact]
    public async Task SharedCustomerVendorCanRequestRecoveryButAdministratorCannot()
    {
        using var root = new ShopZaApiFactory(Environment.GetEnvironmentVariable("SHOPZA_TEST_CONNECTION")!);
        using var factory = Enabled(root);
        var user = await CreateUserAsync(factory, "Customer", additionalRole: "Vendor");
        try
        {
            await using var scope = factory.Services.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<ShopZaDbContext>();
            var reset = scope.ServiceProvider.GetRequiredService<IPasswordResetService>();
            var payload = JsonSerializer.Serialize(new { UserId = user.Id });
            await reset.RequestAsync(user.Email!, CancellationToken.None);
            Assert.Equal(1, await db.OutboxMessages.CountAsync(item =>
                item.Type == PasswordResetService.MessageType && EF.Functions.JsonContains(item.Payload, payload)));
            var users = scope.ServiceProvider.GetRequiredService<UserManager<ShopZaUser>>();
            Assert.True((await users.AddToRoleAsync((await users.FindByIdAsync(user.Id.ToString()))!, "Administrator")).Succeeded);
            await reset.RequestAsync(user.Email!, CancellationToken.None);
            Assert.Equal(1, await db.OutboxMessages.CountAsync(item =>
                item.Type == PasswordResetService.MessageType && EF.Functions.JsonContains(item.Payload, payload)));
            using var client = Client(factory);
            await SetCsrfAsync(client);
            Assert.Equal(HttpStatusCode.Unauthorized, (await client.PostAsJsonAsync(
                "/api/v1/auth/login", new LoginRequest(user.Email!, Password))).StatusCode);
        }
        finally
        {
            await using var scope = factory.Services.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<ShopZaDbContext>();
            var payload = JsonSerializer.Serialize(new { UserId = user.Id });
            await db.OutboxMessages.Where(item =>
                item.Type == PasswordResetService.MessageType && EF.Functions.JsonContains(item.Payload, payload)).ExecuteDeleteAsync();
            await CleanupAsync(factory, user.Id, []);
        }
    }

    [PostgreSqlFact]
    public async Task PasswordOnlySignInRejectsPendingUnverifiedSuspendedMfaAndAdminAccounts()
    {
        using var root = new ShopZaApiFactory(Environment.GetEnvironmentVariable("SHOPZA_TEST_CONNECTION")!);
        using var factory = Enabled(root);
        var accounts = new List<ShopZaUser>();
        try
        {
            accounts.Add(await CreateUserAsync(factory, "Customer"));
            accounts.Add(await CreateUserAsync(factory, "Vendor", confirmed: false));
            accounts.Add(await CreateUserAsync(factory, "Vendor", status: "Suspended"));
            accounts.Add(await CreateUserAsync(factory, "Vendor", twoFactor: true));
            accounts.Add(await CreateUserAsync(factory, "Vendor", additionalRole: "Administrator"));
            await using (var scope = factory.Services.CreateAsyncScope())
            {
                var db = scope.ServiceProvider.GetRequiredService<ShopZaDbContext>();
                db.VendorRoleRequests.Add(new VendorRoleRequest { UserId = accounts[0].Id, Status = "Pending", RequestedAt = DateTimeOffset.UtcNow });
                await db.SaveChangesAsync();
            }
            using var client = Client(factory);
            foreach (var account in accounts)
            {
                await SetCsrfAsync(client);
                using var response = await client.PostAsJsonAsync("/api/v1/vendors/auth/login", new LoginRequest(account.Email!, Password));
                Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
            }
            Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/v1/vendors/auth/session")).StatusCode);
        }
        finally
        {
            foreach (var user in accounts) await CleanupAsync(factory, user.Id, []);
        }
    }

    private static WebApplicationFactory<Program> Enabled(ShopZaApiFactory root) =>
        root.WithWebHostBuilder(builder => builder.ConfigureAppConfiguration((_, config) =>
            config.AddInMemoryCollection(new Dictionary<string, string?> { ["VendorAuthentication:Mode"] = "PasswordOnly" })));

    private static HttpClient Client(WebApplicationFactory<Program> factory, string? cookie = null)
    {
        var client = factory.CreateClient(new WebApplicationFactoryClientOptions
        {
            BaseAddress = new Uri("https://localhost"),
            HandleCookies = cookie is null
        });
        if (cookie is not null) client.DefaultRequestHeaders.Add("Cookie", cookie);
        return client;
    }

    private static async Task SetCsrfAsync(HttpClient client)
    {
        using var response = await client.GetAsync("/api/v1/vendors/auth/antiforgery");
        response.EnsureSuccessStatusCode();
        using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        client.DefaultRequestHeaders.Remove("X-CSRF-TOKEN");
        client.DefaultRequestHeaders.Add("X-CSRF-TOKEN", body.RootElement.GetProperty("token").GetString());
    }

    private static async Task<ShopZaUser> CreateUserAsync(WebApplicationFactory<Program> factory, string role,
        bool confirmed = true, string status = "Active", bool twoFactor = false, string? additionalRole = null)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<ShopZaDbContext>();
        await db.Database.MigrateAsync();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<ShopZaUser>>();
        var email = $"vendor-login-{Guid.NewGuid():N}@example.test";
        var user = new ShopZaUser
        {
            UserName = email, Email = email, EmailConfirmed = confirmed, Status = status, TwoFactorEnabled = twoFactor,
            FirstName = "Test", LastName = "Vendor", CreatedAt = DateTimeOffset.UtcNow, UpdatedAt = DateTimeOffset.UtcNow
        };
        Assert.True((await users.CreateAsync(user, Password)).Succeeded);
        Assert.True((await users.AddToRoleAsync(user, role)).Succeeded);
        if (additionalRole is not null) Assert.True((await users.AddToRoleAsync(user, additionalRole)).Succeeded);
        return user;
    }

    private static async Task CleanupAsync(WebApplicationFactory<Program> factory, Guid userId, IEnumerable<string> cookies)
    {
        var options = factory.Services.GetRequiredService<IOptionsMonitor<CookieAuthenticationOptions>>()
            .Get(VendorAuthenticationService.SessionScheme);
        foreach (var cookie in cookies)
        {
            var ticket = options.TicketDataFormat.Unprotect(cookie[(cookie.IndexOf('=') + 1)..]);
            var key = ticket?.Principal.FindFirst("Microsoft.AspNetCore.Authentication.Cookies-SessionId")?.Value;
            if (key is not null) await factory.Services.GetRequiredService<VendorTicketStore>().RemoveAsync(key);
        }
        await using var scope = factory.Services.CreateAsyncScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<ShopZaUser>>();
        var user = await users.FindByIdAsync(userId.ToString());
        if (user is not null) Assert.True((await users.DeleteAsync(user)).Succeeded);
    }

    private static async Task<string[]> CustomerSessionRolesAsync(WebApplicationFactory<Program> factory, string cookie)
    {
        var key = CustomerSessionKey(factory, cookie);
        var ticket = await factory.Services.GetRequiredService<CustomerTicketStore>().RetrieveAsync(key);
        Assert.NotNull(ticket);
        return ticket.Principal.FindAll(ClaimTypes.Role).Select(claim => claim.Value).ToArray();
    }

    private static async Task RemoveCustomerSessionAsync(WebApplicationFactory<Program> factory, string cookie) =>
        await factory.Services.GetRequiredService<CustomerTicketStore>().RemoveAsync(CustomerSessionKey(factory, cookie));

    private static string CustomerSessionKey(WebApplicationFactory<Program> factory, string cookie)
    {
        var options = factory.Services.GetRequiredService<IOptionsMonitor<CookieAuthenticationOptions>>()
            .Get(IdentityConstants.ApplicationScheme);
        var ticket = options.TicketDataFormat.Unprotect(cookie[(cookie.IndexOf('=') + 1)..]);
        return ticket?.Principal.FindFirst("Microsoft.AspNetCore.Authentication.Cookies-SessionId")?.Value
            ?? throw new InvalidOperationException("The customer session cookie is invalid.");
    }
}
