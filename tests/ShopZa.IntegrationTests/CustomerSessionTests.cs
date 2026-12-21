using System.Net;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Options;
using ShopZa.Api.Identity;
using ShopZa.Contracts.Identity;
using ShopZa.Infrastructure.Identity;
using ShopZa.Infrastructure.Persistence;

namespace ShopZa.IntegrationTests;

[Collection("PostgreSql")]
public sealed class CustomerSessionTests
{
    private const string Password = "ValidPass1!";

    [PostgreSqlFact]
    public async Task LegacyBackfillIsBoundedAndReportsUnrecognizedTickets()
    {
        var connection = Environment.GetEnvironmentVariable("SHOPZA_TEST_CONNECTION")!;
        using var factory = new ShopZaApiFactory(connection);
        var email = $"backfill-{Guid.NewGuid():N}@example.test";
        var userId = await CreateCustomerAsync(factory, email, confirmed: true);
        var store = factory.Services.GetRequiredService<CustomerTicketStore>();
        var keys = new List<string>();
        var corruptHash = $"{Guid.NewGuid():N}{Guid.NewGuid():N}".ToUpperInvariant();
        try
        {
            using var client = CreateClient(factory);
            await SetCsrfAsync(client);
            using var login = await client.PostAsJsonAsync("/api/v1/auth/login", new LoginRequest(email, Password));
            Assert.Equal(HttpStatusCode.NoContent, login.StatusCode);
            var cookie = Assert.Single(login.Headers.GetValues("Set-Cookie"),
                value => value.StartsWith("__Host-ShopZa.Session=", StringComparison.Ordinal)).Split(';')[0];
            var options = factory.Services.GetRequiredService<IOptionsMonitor<CookieAuthenticationOptions>>()
                .Get(IdentityConstants.ApplicationScheme);
            var key = options.TicketDataFormat.Unprotect(cookie[(cookie.IndexOf('=') + 1)..])!
                .Principal.FindFirst("Microsoft.AspNetCore.Authentication.Cookies-SessionId")!.Value;
            keys.Add(key);
            var ticket = (await store.RetrieveAsync(key))!;
            for (var i = 0; i < 101; i++) keys.Add(await store.StoreAsync(ticket));
            using (var scope = factory.Services.CreateScope())
            {
                var db = scope.ServiceProvider.GetRequiredService<ShopZaDbContext>();
                var hashes = keys.Skip(1).Select(HashKey).ToArray();
                await db.CustomerSessions.Where(row => hashes.Contains(row.KeyHash))
                    .ExecuteUpdateAsync(setters => setters.SetProperty(row => row.Portal, (string?)null)
                        .SetProperty(row => row.UserId, (Guid?)null));
                db.CustomerSessions.Add(new CustomerSession
                {
                    KeyHash = corruptHash, ProtectedTicket = [1, 2, 3], ExpiresAt = DateTimeOffset.UtcNow.AddMinutes(10)
                });
                await db.SaveChangesAsync();
            }
            using var first = await client.GetAsync("/api/v1/auth/sessions");
            Assert.Equal(HttpStatusCode.ServiceUnavailable, first.StatusCode);
            using var second = await client.GetAsync("/api/v1/auth/sessions");
            Assert.Equal(HttpStatusCode.OK, second.StatusCode);
            using var json = JsonDocument.Parse(await second.Content.ReadAsStringAsync());
            Assert.True(json.RootElement.GetProperty("incomplete").GetBoolean());
            Assert.Equal(102, json.RootElement.GetProperty("sessions").GetArrayLength());
        }
        finally
        {
            foreach (var key in keys) await store.RemoveAsync(key);
            using var scope = factory.Services.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<ShopZaDbContext>();
            await db.CustomerSessions.Where(row => row.KeyHash == corruptHash).ExecuteDeleteAsync();
            await DeleteCustomerAsync(factory, userId);
        }
    }

    [PostgreSqlFact]
    public async Task CustomerCanListAndRevokeOnlyTheirOwnOtherSessionsIncludingLegacySessions()
    {
        var connection = Environment.GetEnvironmentVariable("SHOPZA_TEST_CONNECTION")!;
        using var factory = new ShopZaApiFactory(connection);
        var email = $"sessions-{Guid.NewGuid():N}@example.test";
        var otherEmail = $"other-{Guid.NewGuid():N}@example.test";
        var userId = await CreateCustomerAsync(factory, email, confirmed: true);
        var otherId = await CreateCustomerAsync(factory, otherEmail, confirmed: true);
        var cookies = new List<string>();
        string? vendorKey = null;
        try
        {
            using var first = CreateClient(factory);
            using var second = CreateClient(factory);
            using var other = CreateClient(factory);
            second.DefaultRequestHeaders.TryAddWithoutValidation("User-Agent", "Mozilla/5.0 (Windows NT 10.0) Chrome/120.0");
            foreach (var (client, account) in new[] { (first, email), (second, email), (other, otherEmail) })
            {
                await SetCsrfAsync(client);
                using var login = await client.PostAsJsonAsync("/api/v1/auth/login", new LoginRequest(account, Password));
                Assert.Equal(HttpStatusCode.NoContent, login.StatusCode);
                cookies.Add(Assert.Single(login.Headers.GetValues("Set-Cookie"),
                    value => value.StartsWith("__Host-ShopZa.Session=", StringComparison.Ordinal)).Split(';')[0]);
            }
            var options = factory.Services.GetRequiredService<IOptionsMonitor<CookieAuthenticationOptions>>()
                .Get(IdentityConstants.ApplicationScheme);
            string Key(string cookie) => options.TicketDataFormat.Unprotect(cookie[(cookie.IndexOf('=') + 1)..])!
                .Principal.FindFirst("Microsoft.AspNetCore.Authentication.Cookies-SessionId")!.Value;
            var firstHash = HashKey(Key(cookies[0]));
            var secondHash = HashKey(Key(cookies[1]));
            var customerStore = factory.Services.GetRequiredService<CustomerTicketStore>();
            var vendorStore = factory.Services.GetRequiredService<VendorTicketStore>();
            vendorKey = await vendorStore.StoreAsync((await customerStore.RetrieveAsync(Key(cookies[0])))!);
            var vendorHash = HashKey(vendorKey);
            using (var scope = factory.Services.CreateScope())
            {
                var db = scope.ServiceProvider.GetRequiredService<ShopZaDbContext>();
                await db.CustomerSessions.Where(row => row.KeyHash == secondHash || row.KeyHash == vendorHash)
                    .ExecuteUpdateAsync(setters => setters.SetProperty(row => row.UserId, (Guid?)null)
                        .SetProperty(row => row.Portal, (string?)null).SetProperty(row => row.IssuedAt, (DateTimeOffset?)null));
            }
            using var list = await first.GetAsync("/api/v1/auth/sessions");
            Assert.Equal(HttpStatusCode.OK, list.StatusCode);
            Assert.True(list.Headers.CacheControl?.NoStore);
            using var json = JsonDocument.Parse(await list.Content.ReadAsStringAsync());
            var entries = json.RootElement.GetProperty("sessions").EnumerateArray().ToArray();
            Assert.Equal(2, entries.Length);
            Assert.Contains(entries, row => row.GetProperty("id").GetString() == firstHash && row.GetProperty("current").GetBoolean());
            Assert.Contains(entries, row => row.GetProperty("id").GetString() == secondHash && !row.GetProperty("current").GetBoolean());
            Assert.Equal("Chrome on Windows", entries.Single(row => row.GetProperty("id").GetString() == secondHash)
                .GetProperty("device").GetString());
            Assert.False(json.RootElement.GetProperty("incomplete").GetBoolean());

            await SetCsrfAsync(other);
            Assert.Equal(HttpStatusCode.NotFound, (await other.PostAsync($"/api/v1/auth/sessions/{secondHash}/revoke", null)).StatusCode);
            first.DefaultRequestHeaders.Remove("X-CSRF-TOKEN");
            Assert.Equal(HttpStatusCode.BadRequest, (await first.PostAsync($"/api/v1/auth/sessions/{secondHash}/revoke", null)).StatusCode);
            await SetCsrfAsync(first);
            Assert.Equal(HttpStatusCode.NotFound, (await first.PostAsync($"/api/v1/auth/sessions/{firstHash}/revoke", null)).StatusCode);
            Assert.Equal(HttpStatusCode.NotFound, (await first.PostAsync($"/api/v1/auth/sessions/{vendorHash}/revoke", null)).StatusCode);
            Assert.Equal(HttpStatusCode.NoContent, (await first.PostAsync($"/api/v1/auth/sessions/{secondHash}/revoke", null)).StatusCode);
            Assert.Equal(HttpStatusCode.Unauthorized, (await second.GetAsync("/api/v1/auth/session")).StatusCode);
            Assert.Equal(HttpStatusCode.NoContent, (await first.GetAsync("/api/v1/auth/session")).StatusCode);
            using (var scope = factory.Services.CreateScope())
            {
                var users = scope.ServiceProvider.GetRequiredService<UserManager<ShopZaUser>>();
                var user = (await users.FindByIdAsync(userId.ToString()))!;
                Assert.True((await users.UpdateSecurityStampAsync(user)).Succeeded);
            }
            using var fresh = CreateClient(factory);
            await SetCsrfAsync(fresh);
            using var freshLogin = await fresh.PostAsJsonAsync("/api/v1/auth/login", new LoginRequest(email, Password));
            Assert.Equal(HttpStatusCode.NoContent, freshLogin.StatusCode);
            cookies.Add(Assert.Single(freshLogin.Headers.GetValues("Set-Cookie"),
                value => value.StartsWith("__Host-ShopZa.Session=", StringComparison.Ordinal)).Split(';')[0]);
            using var freshList = await fresh.GetAsync("/api/v1/auth/sessions");
            using var freshJson = JsonDocument.Parse(await freshList.Content.ReadAsStringAsync());
            Assert.Single(freshJson.RootElement.GetProperty("sessions").EnumerateArray());
        }
        finally
        {
            if (vendorKey is not null) await factory.Services.GetRequiredService<VendorTicketStore>().RemoveAsync(vendorKey);
            await DeleteSessionCookiesAsync(factory, cookies);
            await DeleteCustomerAsync(factory, userId);
            await DeleteCustomerAsync(factory, otherId);
        }
    }

    [PostgreSqlFact]
    public async Task SessionMetadataDistinguishesCustomerAndVendorWithoutInvalidatingLegacyTickets()
    {
        var connection = Environment.GetEnvironmentVariable("SHOPZA_TEST_CONNECTION")!;
        using var factory = new ShopZaApiFactory(connection);
        using (var scope = factory.Services.CreateScope())
            await scope.ServiceProvider.GetRequiredService<ShopZaDbContext>().Database.MigrateAsync();
        var customerStore = factory.Services.GetRequiredService<CustomerTicketStore>();
        var vendorStore = factory.Services.GetRequiredService<VendorTicketStore>();
        var userId = Guid.NewGuid();
        var issued = DateTimeOffset.UtcNow;
        var ticket = new AuthenticationTicket(
            new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, userId.ToString())], "test")),
            new AuthenticationProperties { IssuedUtc = issued, ExpiresUtc = issued.AddMinutes(10) },
            IdentityConstants.ApplicationScheme);
        var customerKey = await customerStore.StoreAsync(ticket);
        var vendorKey = await vendorStore.StoreAsync(ticket);
        try
        {
            using var scope = factory.Services.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<ShopZaDbContext>();
            var customer = await db.CustomerSessions.SingleAsync(row => row.KeyHash == HashKey(customerKey));
            var vendor = await db.CustomerSessions.SingleAsync(row => row.KeyHash == HashKey(vendorKey));
            Assert.Equal(userId, customer.UserId);
            Assert.Equal("Customer", customer.Portal);
            Assert.Equal(issued.ToUnixTimeSeconds(), customer.IssuedAt!.Value.ToUnixTimeSeconds());
            Assert.Equal(userId, vendor.UserId);
            Assert.Equal("Vendor", vendor.Portal);
            await db.GetService<IMigrator>().MigrateAsync("20261219133858_VendorRegistrations");
            await db.Database.MigrateAsync();
            db.ChangeTracker.Clear();
            var legacy = await db.CustomerSessions.SingleAsync(row => row.KeyHash == HashKey(customerKey));
            Assert.Null(legacy.UserId);
            Assert.Null(legacy.Portal);
            Assert.Null(legacy.IssuedAt);
            Assert.NotNull(await customerStore.RetrieveAsync(customerKey));
        }
        finally
        {
            await customerStore.RemoveAsync(customerKey);
            await vendorStore.RemoveAsync(vendorKey);
        }
    }

    [PostgreSqlFact]
    public async Task ReLoginAndAccountSwitchIssueIndependentSessionsDespitePendingRefresh()
    {
        var connection = Environment.GetEnvironmentVariable("SHOPZA_TEST_CONNECTION")!;
        using var factory = new ShopZaApiFactory(connection);
        var firstEmail = $"first-{Guid.NewGuid():N}@example.test";
        var secondEmail = $"second-{Guid.NewGuid():N}@example.test";
        var firstId = await CreateCustomerAsync(factory, firstEmail, confirmed: true);
        Guid? secondId = null;
        var cookies = new List<string>();
        try
        {
            secondId = await CreateCustomerAsync(factory, secondEmail, confirmed: true);
            var options = factory.Services.GetRequiredService<IOptionsMonitor<CookieAuthenticationOptions>>()
                .Get(IdentityConstants.ApplicationScheme);
            options.Events.OnCheckSlidingExpiration = context =>
            {
                context.ShouldRenew = true;
                return Task.CompletedTask;
            };

            using var client = CreateClient(factory);
            foreach (var email in new[] { firstEmail, firstEmail, secondEmail })
            {
                await SetCsrfAsync(client);
                using var login = await client.PostAsJsonAsync("/api/v1/auth/login", new LoginRequest(email, Password));
                Assert.Equal(HttpStatusCode.NoContent, login.StatusCode);
                cookies.Add(Assert.Single(login.Headers.GetValues("Set-Cookie"),
                    value => value.StartsWith("__Host-ShopZa.Session=", StringComparison.Ordinal)).Split(';')[0]);
            }
            Assert.Equal(3, cookies.Distinct().Count());
            Assert.Equal(firstId.ToString(), await SessionUserIdAsync(factory, cookies[0]));
            Assert.Equal(firstId.ToString(), await SessionUserIdAsync(factory, cookies[1]));
            Assert.Equal(secondId.ToString(), await SessionUserIdAsync(factory, cookies[2]));

            await SetCsrfAsync(client);
            using var logout = await client.PostAsync("/api/v1/auth/logout", null);
            Assert.Equal(HttpStatusCode.NoContent, logout.StatusCode);
            Assert.Null(await SessionUserIdAsync(factory, cookies[2]));
            Assert.Equal(firstId.ToString(), await SessionUserIdAsync(factory, cookies[0]));
            Assert.Equal(firstId.ToString(), await SessionUserIdAsync(factory, cookies[1]));

            using var replay = CreateReplayClient(factory, cookies[2]);
            using var csrfResponse = await replay.GetAsync("/api/v1/auth/antiforgery");
            csrfResponse.EnsureSuccessStatusCode();
            using var csrfBody = JsonDocument.Parse(await csrfResponse.Content.ReadAsStringAsync());
            var csrfCookie = Assert.Single(csrfResponse.Headers.GetValues("Set-Cookie"),
                value => value.StartsWith("__Host-ShopZa.Antiforgery=", StringComparison.Ordinal)).Split(';')[0];
            replay.DefaultRequestHeaders.Remove("Cookie");
            replay.DefaultRequestHeaders.Add("Cookie", $"{cookies[2]}; {csrfCookie}");
            replay.DefaultRequestHeaders.Add("X-CSRF-TOKEN", csrfBody.RootElement.GetProperty("token").GetString());
            using var newLogin = await replay.PostAsJsonAsync("/api/v1/auth/login",
                new LoginRequest(firstEmail, Password));
            Assert.Equal(HttpStatusCode.NoContent, newLogin.StatusCode);
            cookies.Add(Assert.Single(newLogin.Headers.GetValues("Set-Cookie"),
                value => value.StartsWith("__Host-ShopZa.Session=", StringComparison.Ordinal)).Split(';')[0]);
            Assert.Null(await SessionUserIdAsync(factory, cookies[2]));
            Assert.Equal(firstId.ToString(), await SessionUserIdAsync(factory, cookies[3]));
        }
        finally
        {
            await DeleteSessionCookiesAsync(factory, cookies);
            await DeleteCustomerAsync(factory, firstId);
            if (secondId.HasValue)
                await DeleteCustomerAsync(factory, secondId.Value);
        }
    }

    [PostgreSqlFact]
    public async Task LogoutRevokesOnlyItsCookieAcrossInstancesAndRestart()
    {
        var connection = Environment.GetEnvironmentVariable("SHOPZA_TEST_CONNECTION")!;
        using var factory = new ShopZaApiFactory(connection);
        var email = $"replay-{Guid.NewGuid():N}@example.test";
        var userId = await CreateCustomerAsync(factory, email, confirmed: true);
        var cookies = new List<string>();
        try
        {
            using var first = CreateClient(factory);
            using var second = CreateClient(factory);
            foreach (var client in new[] { first, second })
            {
                await SetCsrfAsync(client);
                using var login = await client.PostAsJsonAsync("/api/v1/auth/login", new LoginRequest(email, Password));
                Assert.Equal(HttpStatusCode.NoContent, login.StatusCode);
                cookies.Add(Assert.Single(login.Headers.GetValues("Set-Cookie"),
                    value => value.StartsWith("__Host-ShopZa.Session=", StringComparison.Ordinal)).Split(';')[0]);
            }
            Assert.NotEqual(cookies[0], cookies[1]);

            using (var otherInstance = new ShopZaApiFactory(connection))
            using (var replay = CreateReplayClient(otherInstance, cookies[0]))
            {
                using var beforeLogout = await replay.GetAsync("/api/v1/auth/session");
                Assert.Equal(HttpStatusCode.NoContent, beforeLogout.StatusCode);
            }

            await SetCsrfAsync(first);
            using var logout = await first.PostAsync("/api/v1/auth/logout", null);
            Assert.Equal(HttpStatusCode.NoContent, logout.StatusCode);

            using var restarted = new ShopZaApiFactory(connection);
            using var revoked = CreateReplayClient(restarted, cookies[0]);
            using var active = CreateReplayClient(restarted, cookies[1]);
            using var revokedResponse = await revoked.GetAsync("/api/v1/auth/session");
            using var activeResponse = await active.GetAsync("/api/v1/auth/session");
            Assert.Equal(HttpStatusCode.Unauthorized, revokedResponse.StatusCode);
            Assert.Equal(HttpStatusCode.NoContent, activeResponse.StatusCode);
        }
        finally
        {
            await DeleteSessionCookiesAsync(factory, cookies);
            await DeleteCustomerAsync(factory, userId);
        }
    }

    [PostgreSqlFact]
    public async Task StoreRejectsExpiredAndTamperedTicketsAndCannotRenewRevokedSession()
    {
        var connection = Environment.GetEnvironmentVariable("SHOPZA_TEST_CONNECTION")!;
        using var factory = new ShopZaApiFactory(connection);
        using (var scope = factory.Services.CreateScope())
            await scope.ServiceProvider.GetRequiredService<ShopZaDbContext>().Database.MigrateAsync();
        var store = factory.Services.GetRequiredService<CustomerTicketStore>();
        var ticket = new AuthenticationTicket(
            new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, Guid.NewGuid().ToString())], "test")),
            new AuthenticationProperties { ExpiresUtc = DateTimeOffset.UtcNow.AddMinutes(10) },
            IdentityConstants.ApplicationScheme);
        var keys = new List<string>();
        try
        {
            var revoked = await store.StoreAsync(ticket);
            keys.Add(revoked);
            Assert.NotNull(await store.RetrieveAsync(revoked));
            await store.RemoveAsync(revoked);
            await store.RenewAsync(revoked, ticket);
            Assert.Null(await store.RetrieveAsync(revoked));

            for (var i = 0; i < 5; i++)
            {
                var racing = await store.StoreAsync(ticket);
                keys.Add(racing);
                await Task.WhenAll(store.RemoveAsync(racing), store.RenewAsync(racing, ticket));
                Assert.Null(await store.RetrieveAsync(racing));
            }

            var expired = await store.StoreAsync(ticket);
            keys.Add(expired);
            using (var scope = factory.Services.CreateScope())
            {
                var db = scope.ServiceProvider.GetRequiredService<ShopZaDbContext>();
                await db.CustomerSessions.Where(session => session.KeyHash == HashKey(expired))
                    .ExecuteUpdateAsync(setters => setters.SetProperty(
                        session => session.ExpiresAt, DateTimeOffset.UtcNow.AddSeconds(-1)));
            }
            Assert.Null(await store.RetrieveAsync(expired));
            await store.RenewAsync(expired, ticket);
            Assert.Null(await store.RetrieveAsync(expired));

            var tampered = await store.StoreAsync(ticket);
            keys.Add(tampered);
            using (var scope = factory.Services.CreateScope())
            {
                var db = scope.ServiceProvider.GetRequiredService<ShopZaDbContext>();
                var session = await db.CustomerSessions.SingleAsync(session => session.KeyHash == HashKey(tampered));
                var modified = session.ProtectedTicket.ToArray();
                modified[^1] ^= 1;
                session.ProtectedTicket = modified;
                await db.SaveChangesAsync();
            }
            Assert.Null(await store.RetrieveAsync(tampered));

            var expiredTicket = new AuthenticationTicket(ticket.Principal,
                new AuthenticationProperties { ExpiresUtc = DateTimeOffset.UtcNow.AddSeconds(-1) },
                ticket.AuthenticationScheme);
            var expiredPayload = await store.StoreAsync(expiredTicket);
            keys.Add(expiredPayload);
            using (var scope = factory.Services.CreateScope())
            {
                var db = scope.ServiceProvider.GetRequiredService<ShopZaDbContext>();
                await db.CustomerSessions.Where(session => session.KeyHash == HashKey(expiredPayload))
                    .ExecuteUpdateAsync(setters => setters.SetProperty(
                        session => session.ExpiresAt, DateTimeOffset.UtcNow.AddMinutes(10)));
            }
            Assert.Null(await store.RetrieveAsync(expiredPayload));
        }
        finally
        {
            foreach (var key in keys)
                await store.RemoveAsync(key);
        }
    }

    [PostgreSqlFact]
    public async Task SecurityStampChangesStillInvalidateStoredSessions()
    {
        var connection = Environment.GetEnvironmentVariable("SHOPZA_TEST_CONNECTION")!;
        using var factory = new ShopZaApiFactory(connection);
        var email = $"stamp-{Guid.NewGuid():N}@example.test";
        var userId = await CreateCustomerAsync(factory, email, confirmed: true);
        var cookies = new List<string>();
        try
        {
            factory.Services.GetRequiredService<IOptions<SecurityStampValidatorOptions>>().Value.ValidationInterval =
                TimeSpan.Zero;
            using var client = CreateClient(factory);
            await SetCsrfAsync(client);
            using var login = await client.PostAsJsonAsync("/api/v1/auth/login", new LoginRequest(email, Password));
            Assert.Equal(HttpStatusCode.NoContent, login.StatusCode);
            cookies.Add(Assert.Single(login.Headers.GetValues("Set-Cookie"),
                value => value.StartsWith("__Host-ShopZa.Session=", StringComparison.Ordinal)).Split(';')[0]);
            using (var scope = factory.Services.CreateScope())
            {
                var users = scope.ServiceProvider.GetRequiredService<UserManager<ShopZaUser>>();
                var user = (await users.FindByIdAsync(userId.ToString()))!;
                Assert.True((await users.UpdateSecurityStampAsync(user)).Succeeded);
            }
            using var response = await client.GetAsync("/api/v1/auth/session");
            Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        }
        finally
        {
            await DeleteSessionCookiesAsync(factory, cookies);
            await DeleteCustomerAsync(factory, userId);
        }
    }

    [PostgreSqlFact]
    public async Task SessionStoreOutageFailsClosed()
    {
        var connection = Environment.GetEnvironmentVariable("SHOPZA_TEST_CONNECTION")!;
        using var factory = new ShopZaApiFactory(connection);
        var email = $"outage-{Guid.NewGuid():N}@example.test";
        var userId = await CreateCustomerAsync(factory, email, confirmed: true);
        var cookies = new List<string>();
        var configuration = factory.Services.GetRequiredService<IConfiguration>();
        try
        {
            using var client = CreateClient(factory);
            await SetCsrfAsync(client);
            using var login = await client.PostAsJsonAsync("/api/v1/auth/login", new LoginRequest(email, Password));
            Assert.Equal(HttpStatusCode.NoContent, login.StatusCode);
            cookies.Add(Assert.Single(login.Headers.GetValues("Set-Cookie"),
                value => value.StartsWith("__Host-ShopZa.Session=", StringComparison.Ordinal)).Split(';')[0]);

            configuration["ConnectionStrings:ShopZa"] =
                "Host=127.0.0.1;Port=1;Database=unavailable;Username=unavailable;Timeout=1";
            using var response = await client.GetAsync("/api/v1/auth/session");
            Assert.Equal(HttpStatusCode.InternalServerError, response.StatusCode);
        }
        finally
        {
            configuration["ConnectionStrings:ShopZa"] = connection;
            await DeleteSessionCookiesAsync(factory, cookies);
            await DeleteCustomerAsync(factory, userId);
        }
    }

    [PostgreSqlFact]
    public async Task VerifiedCustomerCanSignInAndOutWithCsrfProtection()
    {
        var connection = Environment.GetEnvironmentVariable("SHOPZA_TEST_CONNECTION")!;
        using var factory = new ShopZaApiFactory(connection);
        var email = $"session-{Guid.NewGuid():N}@example.test";
        var userId = await CreateCustomerAsync(factory, email, confirmed: true);
        try
        {
            using var client = CreateClient(factory);
            using var anonymous = await client.GetAsync("/api/v1/auth/session");
            Assert.Equal(HttpStatusCode.Unauthorized, anonymous.StatusCode);
            Assert.Equal("application/problem+json", anonymous.Content.Headers.ContentType?.MediaType);

            var request = new LoginRequest(email, Password);
            using var noCsrf = await client.PostAsJsonAsync("/api/v1/auth/login", request);
            Assert.Equal(HttpStatusCode.BadRequest, noCsrf.StatusCode);

            await SetCsrfAsync(client);
            using var login = await client.PostAsJsonAsync("/api/v1/auth/login", request);
            Assert.Equal(HttpStatusCode.NoContent, login.StatusCode);
            var cookie = Assert.Single(login.Headers.GetValues("Set-Cookie"),
                value => value.StartsWith("__Host-ShopZa.Session=", StringComparison.Ordinal));
            Assert.Contains("; secure", cookie, StringComparison.OrdinalIgnoreCase);
            Assert.Contains("; httponly", cookie, StringComparison.OrdinalIgnoreCase);
            Assert.Contains("; samesite=strict", cookie, StringComparison.OrdinalIgnoreCase);
            Assert.Contains("; path=/", cookie, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("; domain=", cookie, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("; expires=", cookie, StringComparison.OrdinalIgnoreCase);

            using var signedIn = await client.GetAsync("/api/v1/auth/session");
            Assert.Equal(HttpStatusCode.NoContent, signedIn.StatusCode);
            using var staleToken = await client.PostAsync("/api/v1/auth/logout", null);
            Assert.Equal(HttpStatusCode.BadRequest, staleToken.StatusCode);
            using var stillSignedIn = await client.GetAsync("/api/v1/auth/session");
            Assert.Equal(HttpStatusCode.NoContent, stillSignedIn.StatusCode);

            await SetCsrfAsync(client);
            using var logout = await client.PostAsync("/api/v1/auth/logout", null);
            Assert.Equal(HttpStatusCode.NoContent, logout.StatusCode);
            using var signedOut = await client.GetAsync("/api/v1/auth/session");
            Assert.Equal(HttpStatusCode.Unauthorized, signedOut.StatusCode);
        }
        finally
        {
            await DeleteCustomerAsync(factory, userId);
        }
    }

    [PostgreSqlFact]
    public async Task LoginRejectsUnverifiedInactiveMfaAndNonCustomerAccounts()
    {
        var connection = Environment.GetEnvironmentVariable("SHOPZA_TEST_CONNECTION")!;
        using var factory = new ShopZaApiFactory(connection);
        var email = $"restricted-{Guid.NewGuid():N}@example.test";
        var userId = await CreateCustomerAsync(factory, email, confirmed: false);
        var extraRole = $"test-role-{Guid.NewGuid():N}";
        try
        {
            using var client = CreateClient(factory);
            await SetCsrfAsync(client);
            await AssertRejectedAsync(client, email);

            using (var scope = factory.Services.CreateScope())
            {
                var users = scope.ServiceProvider.GetRequiredService<UserManager<ShopZaUser>>();
                var user = (await users.FindByIdAsync(userId.ToString()))!;
                user.EmailConfirmed = true;
                user.Status = "Disabled";
                Assert.True((await users.UpdateAsync(user)).Succeeded);
            }
            await AssertRejectedAsync(client, email);

            using (var scope = factory.Services.CreateScope())
            {
                var users = scope.ServiceProvider.GetRequiredService<UserManager<ShopZaUser>>();
                var user = (await users.FindByIdAsync(userId.ToString()))!;
                user.Status = "Active";
                user.TwoFactorEnabled = true;
                Assert.True((await users.UpdateAsync(user)).Succeeded);
            }
            await AssertRejectedAsync(client, email);

            using (var scope = factory.Services.CreateScope())
            {
                var users = scope.ServiceProvider.GetRequiredService<UserManager<ShopZaUser>>();
                var roles = scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole<Guid>>>();
                Assert.True((await roles.CreateAsync(new IdentityRole<Guid>(extraRole))).Succeeded);
                var user = (await users.FindByIdAsync(userId.ToString()))!;
                user.TwoFactorEnabled = false;
                Assert.True((await users.UpdateAsync(user)).Succeeded);
                Assert.True((await users.AddToRoleAsync(user, extraRole)).Succeeded);
            }
            await AssertRejectedAsync(client, email);
        }
        finally
        {
            await DeleteCustomerAsync(factory, userId);
            using var scope = factory.Services.CreateScope();
            var roles = scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole<Guid>>>();
            var role = await roles.FindByNameAsync(extraRole);
            if (role is not null)
                Assert.True((await roles.DeleteAsync(role)).Succeeded);
        }
    }

    [PostgreSqlFact]
    public async Task FailedLoginsTriggerAccountThrottlingAndLockout()
    {
        var connection = Environment.GetEnvironmentVariable("SHOPZA_TEST_CONNECTION")!;
        using var factory = new ShopZaApiFactory(connection);
        var email = $"lockout-{Guid.NewGuid():N}@example.test";
        var userId = await CreateCustomerAsync(factory, email, confirmed: true);
        try
        {
            using var client = CreateClient(factory);
            await SetCsrfAsync(client);
            using var unknown = await client.PostAsJsonAsync("/api/v1/auth/login",
                new LoginRequest($"unknown-{Guid.NewGuid():N}@example.test", Password));
            Assert.Equal(HttpStatusCode.Unauthorized, unknown.StatusCode);
            for (var i = 0; i < 5; i++)
            {
                using var failed = await client.PostAsJsonAsync("/api/v1/auth/login",
                    new LoginRequest(email, "WrongPassword1!"));
                Assert.Equal(HttpStatusCode.Unauthorized, failed.StatusCode);
            }
            using var throttled = await client.PostAsJsonAsync("/api/v1/auth/login", new LoginRequest(email, Password));
            Assert.Equal(HttpStatusCode.TooManyRequests, throttled.StatusCode);
            using (var scope = factory.Services.CreateScope())
            {
                var db = scope.ServiceProvider.GetRequiredService<ShopZaDbContext>();
                var user = await db.Users.AsNoTracking().SingleAsync(user => user.Id == userId);
                Assert.True(user.LockoutEnd > DateTimeOffset.UtcNow);
            }

            using var freshFactory = new ShopZaApiFactory(connection);
            using var freshClient = CreateClient(freshFactory);
            await SetCsrfAsync(freshClient);
            await AssertRejectedAsync(freshClient, email);
        }
        finally
        {
            await DeleteCustomerAsync(factory, userId);
        }
    }

    private static HttpClient CreateClient(ShopZaApiFactory factory) => factory.CreateClient(
        new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost") });

    private static HttpClient CreateReplayClient(ShopZaApiFactory factory, string cookie)
    {
        var client = factory.CreateClient(new WebApplicationFactoryClientOptions
        {
            BaseAddress = new Uri("https://localhost"),
            HandleCookies = false
        });
        client.DefaultRequestHeaders.Add("Cookie", cookie);
        return client;
    }

    private static async Task<string?> SessionUserIdAsync(ShopZaApiFactory factory, string cookie)
    {
        var context = await factory.Server.SendAsync(context =>
        {
            context.Request.Scheme = "https";
            context.Request.Method = "GET";
            context.Request.Path = "/api/v1/auth/session";
            context.Request.Headers.Cookie = cookie;
        });
        return context.User.FindFirstValue(ClaimTypes.NameIdentifier);
    }

    private static async Task DeleteSessionCookiesAsync(ShopZaApiFactory factory, IEnumerable<string> cookies)
    {
        var options = factory.Services.GetRequiredService<IOptionsMonitor<CookieAuthenticationOptions>>()
            .Get(IdentityConstants.ApplicationScheme);
        var store = factory.Services.GetRequiredService<CustomerTicketStore>();
        foreach (var cookie in cookies)
        {
            var ticket = options.TicketDataFormat.Unprotect(cookie[(cookie.IndexOf('=') + 1)..]);
            var key = ticket?.Principal.FindFirst("Microsoft.AspNetCore.Authentication.Cookies-SessionId")?.Value;
            if (key is not null)
                await store.RemoveAsync(key);
        }
    }

    private static string HashKey(string key) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(key)));

    private static async Task SetCsrfAsync(HttpClient client)
    {
        using var response = await client.GetAsync("/api/v1/auth/antiforgery");
        response.EnsureSuccessStatusCode();
        using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        client.DefaultRequestHeaders.Remove("X-CSRF-TOKEN");
        client.DefaultRequestHeaders.Add("X-CSRF-TOKEN", body.RootElement.GetProperty("token").GetString());
    }

    private static async Task AssertRejectedAsync(HttpClient client, string email)
    {
        using var response = await client.PostAsJsonAsync("/api/v1/auth/login", new LoginRequest(email, Password));
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        using var session = await client.GetAsync("/api/v1/auth/session");
        Assert.Equal(HttpStatusCode.Unauthorized, session.StatusCode);
    }

    private static async Task<Guid> CreateCustomerAsync(ShopZaApiFactory factory, string email, bool confirmed)
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ShopZaDbContext>();
        await db.Database.MigrateAsync();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<ShopZaUser>>();
        var user = new ShopZaUser
        {
            UserName = email,
            Email = email,
            EmailConfirmed = confirmed,
            FirstName = "Test",
            LastName = "Customer",
            Status = "Active",
            CreatedAt = DateTimeOffset.UtcNow,
            UpdatedAt = DateTimeOffset.UtcNow
        };
        var result = await users.CreateAsync(user, Password);
        Assert.True(result.Succeeded, string.Join("; ", result.Errors.Select(error => error.Description)));
        Assert.True((await users.AddToRoleAsync(user, "Customer")).Succeeded);
        return user.Id;
    }

    private static async Task DeleteCustomerAsync(ShopZaApiFactory factory, Guid userId)
    {
        using var scope = factory.Services.CreateScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<ShopZaUser>>();
        var user = await users.FindByIdAsync(userId.ToString());
        if (user is not null)
            Assert.True((await users.DeleteAsync(user)).Succeeded);
    }
}
