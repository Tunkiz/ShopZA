using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using ShopZa.Api.Identity;
using ShopZa.Contracts.Identity;
using ShopZa.Infrastructure.Identity;
using ShopZa.Infrastructure.Persistence;

namespace ShopZa.IntegrationTests;

[Collection("PostgreSql")]
public sealed class AdminSignInTests
{
    private const string Password = "AdminPassword1!";

    [PostgreSqlFact]
    public async Task DisabledSignInReportsUnavailable()
    {
        using var factory = new ShopZaApiFactory(Environment.GetEnvironmentVariable("SHOPZA_TEST_CONNECTION")!);
        using var client = Client(factory);
        await CsrfAsync(client);
        Assert.Equal(HttpStatusCode.ServiceUnavailable, (await client.PostAsJsonAsync(
            "/api/v1/admin/auth/login", new LoginRequest("admin@example.test", Password))).StatusCode);
    }

    [Fact]
    public void EnabledSignInRequiresExplicitSafeSettings()
    {
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["AdminAuthentication:Enabled"] = "true"
        }).Build();
        Assert.Throws<InvalidOperationException>(() => AdminAuthenticationSettings.FromConfiguration(configuration));
    }

    [PostgreSqlFact]
    public async Task AdminNeedsBothFactorsAndLogoutRevokesSession()
    {
        using var root = new ShopZaApiFactory(Environment.GetEnvironmentVariable("SHOPZA_TEST_CONNECTION")!);
        using var factory = EnabledFactory(root);
        var (id, email, key) = await CreateAdminAsync(factory);
        string? cookie = null;
        try
        {
            using var client = Client(factory);
            Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/v1/admin/auth/session")).StatusCode);
            Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsJsonAsync("/api/v1/admin/auth/login",
                new LoginRequest(email, Password))).StatusCode);

            await CsrfAsync(client);
            using var login = await client.PostAsJsonAsync("/api/v1/admin/auth/login", new LoginRequest(email, Password));
            Assert.Equal(HttpStatusCode.NoContent, login.StatusCode);
            var challenge = Assert.Single(login.Headers.GetValues("Set-Cookie"),
                value => value.StartsWith("__Host-ShopZa.AdminChallenge=", StringComparison.Ordinal)).Split(';')[0];
            Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/v1/admin/auth/session")).StatusCode);

            await CsrfAsync(client);
            Assert.Equal(HttpStatusCode.Unauthorized, (await client.PostAsJsonAsync("/api/v1/admin/auth/verify",
                new AdminMfaRequest("abcdef"))).StatusCode);
            var code = AdminBootstrapTests.CurrentCode(key);
            await CsrfAsync(client);
            using var verified = await client.PostAsJsonAsync("/api/v1/admin/auth/verify", new AdminMfaRequest(code));
            Assert.Equal(HttpStatusCode.NoContent, verified.StatusCode);
            cookie = Assert.Single(verified.Headers.GetValues("Set-Cookie"),
                value => value.StartsWith("__Host-ShopZa.AdminSession=", StringComparison.Ordinal)).Split(';')[0];
            Assert.Equal(HttpStatusCode.NoContent, (await client.GetAsync("/api/v1/admin/auth/session")).StatusCode);
            Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/v1/auth/session")).StatusCode);

            using (var replay = Client(factory, challenge))
            {
                await CsrfAsync(replay);
                Assert.Equal(HttpStatusCode.Unauthorized, (await replay.PostAsJsonAsync(
                    "/api/v1/admin/auth/verify", new AdminMfaRequest(code))).StatusCode);
            }

            await CsrfAsync(client);
            Assert.Equal(HttpStatusCode.NoContent, (await client.PostAsync("/api/v1/admin/auth/logout", null)).StatusCode);
            using (var replay = Client(factory, cookie))
                Assert.Equal(HttpStatusCode.Unauthorized, (await replay.GetAsync("/api/v1/admin/auth/session")).StatusCode);

            await CsrfAsync(client);
            Assert.Equal(HttpStatusCode.NoContent, (await client.PostAsJsonAsync(
                "/api/v1/admin/auth/login", new LoginRequest(email, Password))).StatusCode);
            await CsrfAsync(client);
            Assert.Equal(HttpStatusCode.Unauthorized, (await client.PostAsJsonAsync(
                "/api/v1/admin/auth/verify", new AdminMfaRequest(code))).StatusCode);
            var nextCode = AdminBootstrapTests.CurrentCode(key, 1);
            Assert.NotEqual(code, nextCode);
            await CsrfAsync(client);
            Assert.Equal(HttpStatusCode.NoContent, (await client.PostAsJsonAsync(
                "/api/v1/admin/auth/verify", new AdminMfaRequest(nextCode))).StatusCode);
            await CsrfAsync(client);
            Assert.Equal(HttpStatusCode.NoContent, (await client.PostAsync("/api/v1/admin/auth/logout", null)).StatusCode);
            await CsrfAsync(client);
            Assert.Equal(HttpStatusCode.NoContent, (await client.PostAsJsonAsync(
                "/api/v1/admin/auth/login", new LoginRequest(email, Password))).StatusCode);
            await CsrfAsync(client);
            Assert.Equal(HttpStatusCode.Unauthorized, (await client.PostAsJsonAsync(
                "/api/v1/admin/auth/verify", new AdminMfaRequest(code))).StatusCode);
        }
        finally
        {
            await CleanupAsync(factory, id, cookie);
        }
    }

    [PostgreSqlFact]
    public async Task OrderMonitoringRequiresAnMfaAuthenticatedAdmin()
    {
        using var root = new ShopZaApiFactory(Environment.GetEnvironmentVariable("SHOPZA_TEST_CONNECTION")!);
        using var factory = EnabledFactory(root);
        var (id, email, key) = await CreateAdminAsync(factory);
        string? cookie = null;
        try
        {
            using var client = Client(factory);
            Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/v1/admin/orders")).StatusCode);
            Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync($"/api/v1/admin/orders/{Guid.NewGuid()}")).StatusCode);
            await CsrfAsync(client);
            Assert.Equal(HttpStatusCode.NoContent, (await client.PostAsJsonAsync(
                "/api/v1/admin/auth/login", new LoginRequest(email, Password))).StatusCode);
            Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/v1/admin/orders")).StatusCode);
            await CsrfAsync(client);
            using var verified = await client.PostAsJsonAsync("/api/v1/admin/auth/verify",
                new AdminMfaRequest(AdminBootstrapTests.CurrentCode(key)));
            Assert.Equal(HttpStatusCode.NoContent, verified.StatusCode);
            cookie = Assert.Single(verified.Headers.GetValues("Set-Cookie"),
                value => value.StartsWith("__Host-ShopZa.AdminSession=", StringComparison.Ordinal)).Split(';')[0];
            using var orders = await client.GetAsync("/api/v1/admin/orders?page=1&pageSize=10");
            Assert.Equal(HttpStatusCode.OK, orders.StatusCode);
            Assert.Equal("no-store", orders.Headers.CacheControl?.ToString());
            Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync($"/api/v1/admin/orders/{Guid.NewGuid()}")).StatusCode);
            Assert.Equal(HttpStatusCode.BadRequest, (await client.GetAsync("/api/v1/admin/orders?page=0")).StatusCode);
        }
        finally
        {
            await CleanupAsync(factory, id, cookie);
        }
    }

    [PostgreSqlFact]
    public async Task AdminFailuresLockAccountAcrossInstances()
    {
        using var root = new ShopZaApiFactory(Environment.GetEnvironmentVariable("SHOPZA_TEST_CONNECTION")!);
        using var factory = EnabledFactory(root);
        var (id, email, _) = await CreateAdminAsync(factory);
        try
        {
            using var client = Client(factory);
            for (var i = 0; i < 3; i++)
            {
                await CsrfAsync(client);
                Assert.Equal(HttpStatusCode.Unauthorized, (await client.PostAsJsonAsync(
                    "/api/v1/admin/auth/login", new LoginRequest(email, "WrongPassword1!"))).StatusCode);
            }
            using var secondRoot = new ShopZaApiFactory(Environment.GetEnvironmentVariable("SHOPZA_TEST_CONNECTION")!);
            using var secondFactory = EnabledFactory(secondRoot);
            using var secondClient = Client(secondFactory);
            await CsrfAsync(secondClient);
            Assert.Equal(HttpStatusCode.Unauthorized, (await secondClient.PostAsJsonAsync(
                "/api/v1/admin/auth/login", new LoginRequest(email, Password))).StatusCode);
        }
        finally
        {
            await CleanupAsync(factory, id, null);
        }
    }

    [PostgreSqlFact]
    public async Task RepeatedMfaFailuresLockTheAccount()
    {
        using var root = new ShopZaApiFactory(Environment.GetEnvironmentVariable("SHOPZA_TEST_CONNECTION")!);
        using var factory = EnabledFactory(root);
        var (id, email, key) = await CreateAdminAsync(factory);
        try
        {
            using var client = Client(factory);
            await CsrfAsync(client);
            Assert.Equal(HttpStatusCode.NoContent, (await client.PostAsJsonAsync(
                "/api/v1/admin/auth/login", new LoginRequest(email, Password))).StatusCode);
            for (var i = 0; i < 3; i++)
            {
                await CsrfAsync(client);
                Assert.Equal(HttpStatusCode.Unauthorized, (await client.PostAsJsonAsync(
                    "/api/v1/admin/auth/verify", new AdminMfaRequest("abcdef"))).StatusCode);
            }
            await CsrfAsync(client);
            Assert.Equal(HttpStatusCode.Unauthorized, (await client.PostAsJsonAsync(
                "/api/v1/admin/auth/verify", new AdminMfaRequest(AdminBootstrapTests.CurrentCode(key)))).StatusCode);
            Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/v1/admin/auth/session")).StatusCode);
        }
        finally
        {
            await CleanupAsync(factory, id, null);
        }
    }

    [PostgreSqlFact]
    public async Task CustomerLoginCannotLockAnAdministrator()
    {
        using var root = new ShopZaApiFactory(Environment.GetEnvironmentVariable("SHOPZA_TEST_CONNECTION")!);
        using var factory = EnabledFactory(root);
        var (id, email, _) = await CreateAdminAsync(factory);
        try
        {
            using var client = Client(factory);
            using var csrfResponse = await client.GetAsync("/api/v1/auth/antiforgery");
            using var body = JsonDocument.Parse(await csrfResponse.Content.ReadAsStringAsync());
            client.DefaultRequestHeaders.Add("X-CSRF-TOKEN", body.RootElement.GetProperty("token").GetString());
            for (var i = 0; i < 5; i++)
                Assert.Equal(HttpStatusCode.Unauthorized, (await client.PostAsJsonAsync(
                    "/api/v1/auth/login", new LoginRequest(email, "WrongPassword1!"))).StatusCode);
            await using var scope = factory.Services.CreateAsyncScope();
            var users = scope.ServiceProvider.GetRequiredService<UserManager<ShopZaUser>>();
            var user = (await users.FindByIdAsync(id.ToString()))!;
            Assert.Equal(0, await users.GetAccessFailedCountAsync(user));
            Assert.False(await users.IsLockedOutAsync(user));
        }
        finally
        {
            await CleanupAsync(factory, id, null);
        }
    }

    [PostgreSqlFact]
    public async Task AbsoluteLifetimeCannotBeExtendedByASlidingSession()
    {
        using var root = new ShopZaApiFactory(Environment.GetEnvironmentVariable("SHOPZA_TEST_CONNECTION")!);
        using var factory = EnabledFactory(root);
        var (id, email, key) = await CreateAdminAsync(factory);
        string? cookie = null;
        try
        {
            using var client = Client(factory);
            await CsrfAsync(client);
            Assert.Equal(HttpStatusCode.NoContent, (await client.PostAsJsonAsync(
                "/api/v1/admin/auth/login", new LoginRequest(email, Password))).StatusCode);
            await CsrfAsync(client);
            using var verified = await client.PostAsJsonAsync(
                "/api/v1/admin/auth/verify", new AdminMfaRequest(AdminBootstrapTests.CurrentCode(key)));
            Assert.Equal(HttpStatusCode.NoContent, verified.StatusCode);
            cookie = Assert.Single(verified.Headers.GetValues("Set-Cookie"),
                value => value.StartsWith("__Host-ShopZa.AdminSession=", StringComparison.Ordinal)).Split(';')[0];

            var options = factory.Services.GetRequiredService<IOptionsMonitor<CookieAuthenticationOptions>>()
                .Get(AdminAuthenticationService.SessionScheme);
            var cookieTicket = options.TicketDataFormat.Unprotect(cookie[(cookie.IndexOf('=') + 1)..])!;
            var sessionKey = cookieTicket.Principal.FindFirst("Microsoft.AspNetCore.Authentication.Cookies-SessionId")!.Value;
            var store = factory.Services.GetRequiredService<AdminTicketStore>();
            var ticket = (await store.RetrieveAsync(sessionKey))!;
            ticket.Properties.Items[AdminSessionValidator.AbsoluteExpiryKey] = DateTimeOffset.UtcNow.AddSeconds(-1)
                .ToString("O", System.Globalization.CultureInfo.InvariantCulture);
            await store.RenewAsync(sessionKey, ticket);
            Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/v1/admin/auth/session")).StatusCode);
        }
        finally
        {
            await CleanupAsync(factory, id, cookie);
        }
    }

    [PostgreSqlFact]
    public async Task ChangingAdminRoleRevokesExistingSession()
    {
        using var root = new ShopZaApiFactory(Environment.GetEnvironmentVariable("SHOPZA_TEST_CONNECTION")!);
        using var factory = EnabledFactory(root);
        var (id, email, key) = await CreateAdminAsync(factory);
        string? cookie = null;
        try
        {
            using var client = Client(factory);
            await CsrfAsync(client);
            Assert.Equal(HttpStatusCode.NoContent, (await client.PostAsJsonAsync(
                "/api/v1/admin/auth/login", new LoginRequest(email, Password))).StatusCode);
            await CsrfAsync(client);
            using var verified = await client.PostAsJsonAsync(
                "/api/v1/admin/auth/verify", new AdminMfaRequest(AdminBootstrapTests.CurrentCode(key)));
            Assert.Equal(HttpStatusCode.NoContent, verified.StatusCode);
            cookie = Assert.Single(verified.Headers.GetValues("Set-Cookie"),
                value => value.StartsWith("__Host-ShopZa.AdminSession=", StringComparison.Ordinal)).Split(';')[0];

            await using (var scope = factory.Services.CreateAsyncScope())
            {
                var users = scope.ServiceProvider.GetRequiredService<UserManager<ShopZaUser>>();
                var user = (await users.FindByIdAsync(id.ToString()))!;
                Assert.True((await users.RemoveFromRoleAsync(user, "Administrator")).Succeeded);
            }

            Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/v1/admin/auth/session")).StatusCode);
        }
        finally
        {
            await CleanupAsync(factory, id, cookie);
        }
    }

    [PostgreSqlFact]
    public async Task ExpiredChallengeCannotCreateSession()
    {
        using var root = new ShopZaApiFactory(Environment.GetEnvironmentVariable("SHOPZA_TEST_CONNECTION")!);
        using var factory = EnabledFactory(root);
        var (id, email, key) = await CreateAdminAsync(factory);
        try
        {
            using var client = Client(factory);
            await CsrfAsync(client);
            Assert.Equal(HttpStatusCode.NoContent, (await client.PostAsJsonAsync(
                "/api/v1/admin/auth/login", new LoginRequest(email, Password))).StatusCode);
            await using (var scope = factory.Services.CreateAsyncScope())
            {
                var db = scope.ServiceProvider.GetRequiredService<ShopZaDbContext>();
                await db.AdminMfaChallenges.Where(challenge => challenge.UserId == id)
                    .ExecuteUpdateAsync(setters => setters.SetProperty(challenge => challenge.ExpiresAt, DateTimeOffset.UtcNow.AddMinutes(-1)));
            }
            await CsrfAsync(client);
            Assert.Equal(HttpStatusCode.Unauthorized, (await client.PostAsJsonAsync(
                "/api/v1/admin/auth/verify", new AdminMfaRequest(AdminBootstrapTests.CurrentCode(key)))).StatusCode);
            Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/v1/admin/auth/session")).StatusCode);
        }
        finally
        {
            await CleanupAsync(factory, id, null);
        }
    }

    internal static WebApplicationFactory<Program> EnabledFactory(ShopZaApiFactory root) =>
        root.WithWebHostBuilder(builder => builder.ConfigureAppConfiguration((_, configuration) =>
            configuration.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["AdminAuthentication:Enabled"] = "true",
                ["AdminAuthentication:IdleMinutes"] = "10",
                ["AdminAuthentication:AbsoluteMinutes"] = "20",
                ["AdminAuthentication:ChallengeMinutes"] = "5",
                ["AdminAuthentication:FailedAttempts"] = "3",
                ["AdminAuthentication:LockoutMinutes"] = "5",
                ["AdminAuthentication:RequestsPerMinute"] = "29"
            })));

    internal static HttpClient Client(WebApplicationFactory<Program> factory, string? cookie = null)
    {
        var client = factory.CreateClient(new WebApplicationFactoryClientOptions
        {
            BaseAddress = new Uri("https://localhost"),
            HandleCookies = cookie is null
        });
        if (cookie is not null) client.DefaultRequestHeaders.Add("Cookie", cookie);
        return client;
    }

    internal static async Task CsrfAsync(HttpClient client)
    {
        using var response = await client.GetAsync("/api/v1/admin/auth/antiforgery");
        response.EnsureSuccessStatusCode();
        using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        if (client.DefaultRequestHeaders.TryGetValues("Cookie", out var existing) &&
            response.Headers.TryGetValues("Set-Cookie", out var setCookies))
        {
            var antiforgeryCookie = setCookies.Single(value =>
                value.StartsWith("__Host-ShopZa.Antiforgery=", StringComparison.Ordinal)).Split(';')[0];
            var combined = $"{string.Join("; ", existing)}; {antiforgeryCookie}";
            client.DefaultRequestHeaders.Remove("Cookie");
            client.DefaultRequestHeaders.Add("Cookie", combined);
        }
        client.DefaultRequestHeaders.Remove("X-CSRF-TOKEN");
        client.DefaultRequestHeaders.Add("X-CSRF-TOKEN", body.RootElement.GetProperty("token").GetString());
    }

    internal static async Task<(Guid, string, string)> CreateAdminAsync(WebApplicationFactory<Program> factory, string role = "Administrator")
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<ShopZaDbContext>();
        await db.Database.MigrateAsync();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<ShopZaUser>>();
        var email = $"admin-{Guid.NewGuid():N}@example.test";
        var user = new ShopZaUser
        {
            Email = email, UserName = email, EmailConfirmed = true, FirstName = "Test",
            LastName = "Admin", Status = "Active", CreatedAt = DateTimeOffset.UtcNow, UpdatedAt = DateTimeOffset.UtcNow
        };
        Assert.True((await users.CreateAsync(user, Password)).Succeeded);
        Assert.True((await users.AddToRoleAsync(user, role)).Succeeded);
        Assert.True((await users.ResetAuthenticatorKeyAsync(user)).Succeeded);
        Assert.True((await users.SetTwoFactorEnabledAsync(user, true)).Succeeded);
        return (user.Id, email, (await users.GetAuthenticatorKeyAsync(user))!);
    }

    internal static async Task CleanupAsync(WebApplicationFactory<Program> factory, Guid id, string? cookie)
    {
        if (cookie is not null)
        {
            var options = factory.Services.GetRequiredService<IOptionsMonitor<CookieAuthenticationOptions>>()
                .Get(AdminAuthenticationService.SessionScheme);
            var ticket = options.TicketDataFormat.Unprotect(cookie[(cookie.IndexOf('=') + 1)..]);
            var key = ticket?.Principal.FindFirst("Microsoft.AspNetCore.Authentication.Cookies-SessionId")?.Value;
            if (key is not null) await factory.Services.GetRequiredService<AdminTicketStore>().RemoveAsync(key);
        }
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<ShopZaDbContext>();
        await db.AdminInvitations.Where(invitation => invitation.InvitedBy == id ||
            invitation.TargetUserId == id || invitation.EnrollingUserId == id).ExecuteDeleteAsync();
        await db.AdminSecurityEvents.Where(audit => audit.ActorId == id).ExecuteDeleteAsync();
        await db.Users.Where(user => user.Id == id).ExecuteDeleteAsync();
    }
}
