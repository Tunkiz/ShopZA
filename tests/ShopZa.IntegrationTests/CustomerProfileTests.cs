using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using ShopZa.Api.Identity;
using ShopZa.Infrastructure.Identity;
using ShopZa.Infrastructure.Persistence;

namespace ShopZa.IntegrationTests;

[Collection("PostgreSql")]
public sealed class CustomerProfileTests
{
    [PostgreSqlFact]
    public async Task SignOutEverywhereRevokesOnlyTheCurrentUsersSessions()
    {
        using var factory = new ShopZaApiFactory(Environment.GetEnvironmentVariable("SHOPZA_TEST_CONNECTION")!);
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ShopZaDbContext>();
        await db.Database.MigrateAsync();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<ShopZaUser>>();
        var firstUser = NewCustomer();
        var otherUser = NewCustomer();
        foreach (var user in new[] { firstUser, otherUser })
        {
            Assert.True((await users.CreateAsync(user, "ValidPass1!")).Succeeded);
            Assert.True((await users.AddToRoleAsync(user, "Customer")).Succeeded);
        }
        var cookies = new List<string>();
        try
        {
            using var first = factory.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost") });
            using var second = factory.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost") });
            using var other = factory.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost") });
            using var anonymous = factory.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost") });
            await SetCsrfAsync(anonymous);
            Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.PostAsync("/api/v1/auth/logout-everywhere", null)).StatusCode);
            foreach (var (client, email) in new[] { (first, firstUser.Email), (second, firstUser.Email), (other, otherUser.Email) })
            {
                await SetCsrfAsync(client);
                using var login = await client.PostAsJsonAsync("/api/v1/auth/login", new { email, password = "ValidPass1!" });
                Assert.Equal(HttpStatusCode.NoContent, login.StatusCode);
                cookies.Add(Assert.Single(login.Headers.GetValues("Set-Cookie"),
                    value => value.StartsWith("__Host-ShopZa.Session=", StringComparison.Ordinal)).Split(';')[0]);
            }
            first.DefaultRequestHeaders.Remove("X-CSRF-TOKEN");
            Assert.Equal(HttpStatusCode.BadRequest, (await first.PostAsync("/api/v1/auth/logout-everywhere", null)).StatusCode);
            Assert.Equal(HttpStatusCode.NoContent, (await second.GetAsync("/api/v1/auth/session")).StatusCode);
            await SetCsrfAsync(first);
            Assert.Equal(HttpStatusCode.NoContent, (await first.PostAsync("/api/v1/auth/logout-everywhere", null)).StatusCode);
            Assert.Equal(HttpStatusCode.Unauthorized, (await first.GetAsync("/api/v1/auth/session")).StatusCode);
            Assert.Equal(HttpStatusCode.Unauthorized, (await second.GetAsync("/api/v1/auth/session")).StatusCode);
            Assert.Equal(HttpStatusCode.NoContent, (await other.GetAsync("/api/v1/auth/session")).StatusCode);
        }
        finally
        {
            var options = factory.Services.GetRequiredService<IOptionsMonitor<CookieAuthenticationOptions>>()
                .Get(IdentityConstants.ApplicationScheme);
            foreach (var cookie in cookies)
            {
                var ticket = options.TicketDataFormat.Unprotect(cookie[(cookie.IndexOf('=') + 1)..]);
                var key = ticket?.Principal.FindFirst("Microsoft.AspNetCore.Authentication.Cookies-SessionId")?.Value;
                if (key is not null) await factory.Services.GetRequiredService<CustomerTicketStore>().RemoveAsync(key);
            }
            db.ChangeTracker.Clear();
            foreach (var id in new[] { firstUser.Id, otherUser.Id })
            {
                var existing = await users.FindByIdAsync(id.ToString());
                if (existing is not null) Assert.True((await users.DeleteAsync(existing)).Succeeded);
            }
        }
    }

    [PostgreSqlFact]
    public async Task ChangingPasswordRotatesCurrentSessionAndRevokesOtherSessions()
    {
        using var factory = new ShopZaApiFactory(Environment.GetEnvironmentVariable("SHOPZA_TEST_CONNECTION")!);
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ShopZaDbContext>();
        await db.Database.MigrateAsync();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<ShopZaUser>>();
        var user = NewCustomer();
        Assert.True((await users.CreateAsync(user, "ValidPass1!")).Succeeded);
        Assert.True((await users.AddToRoleAsync(user, "Customer")).Succeeded);
        var cookies = new List<string>();
        try
        {
            using var first = factory.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost") });
            using var second = factory.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost") });
            using var anonymous = factory.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost") });
            await SetCsrfAsync(anonymous);
            Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.PostAsJsonAsync("/api/v1/auth/change-password",
                new { currentPassword = "ValidPass1!", newPassword = "ChangedPass1!" })).StatusCode);
            foreach (var client in new[] { first, second })
            {
                await SetCsrfAsync(client);
                using var login = await client.PostAsJsonAsync("/api/v1/auth/login",
                    new { email = user.Email, password = "ValidPass1!" });
                Assert.Equal(HttpStatusCode.NoContent, login.StatusCode);
                cookies.Add(Assert.Single(login.Headers.GetValues("Set-Cookie"),
                    value => value.StartsWith("__Host-ShopZa.Session=", StringComparison.Ordinal)).Split(';')[0]);
            }
            first.DefaultRequestHeaders.Remove("X-CSRF-TOKEN");
            Assert.Equal(HttpStatusCode.BadRequest, (await first.PostAsJsonAsync("/api/v1/auth/change-password",
                new { currentPassword = "ValidPass1!", newPassword = "ChangedPass1!" })).StatusCode);
            await SetCsrfAsync(first);
            Assert.Equal(HttpStatusCode.BadRequest, (await first.PostAsJsonAsync("/api/v1/auth/change-password",
                new { currentPassword = "WrongPass1!", newPassword = "ChangedPass1!" })).StatusCode);
            Assert.Equal(HttpStatusCode.UnprocessableEntity, (await first.PostAsJsonAsync("/api/v1/auth/change-password",
                new { currentPassword = "ValidPass1!", newPassword = "weak" })).StatusCode);
            Assert.Equal(HttpStatusCode.NoContent, (await second.GetAsync("/api/v1/auth/session")).StatusCode);
            using var changed = await first.PostAsJsonAsync("/api/v1/auth/change-password",
                new { currentPassword = "ValidPass1!", newPassword = "ChangedPass1!" });
            Assert.Equal(HttpStatusCode.NoContent, changed.StatusCode);
            var renewedCookie = Assert.Single(changed.Headers.GetValues("Set-Cookie"),
                value => value.StartsWith("__Host-ShopZa.Session=", StringComparison.Ordinal)).Split(';')[0];
            Assert.NotEqual(cookies[0], renewedCookie);
            cookies.Add(renewedCookie);
            Assert.Equal(HttpStatusCode.NoContent, (await first.GetAsync("/api/v1/auth/session")).StatusCode);
            Assert.Equal(HttpStatusCode.Unauthorized, (await second.GetAsync("/api/v1/auth/session")).StatusCode);
            using (var replay = factory.CreateClient(new WebApplicationFactoryClientOptions
            {
                BaseAddress = new Uri("https://localhost"), HandleCookies = false
            }))
            {
                replay.DefaultRequestHeaders.Add("Cookie", cookies[0]);
                Assert.Equal(HttpStatusCode.Unauthorized, (await replay.GetAsync("/api/v1/auth/session")).StatusCode);
            }
            await SetCsrfAsync(anonymous);
            Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.PostAsJsonAsync("/api/v1/auth/login",
                new { email = user.Email, password = "ValidPass1!" })).StatusCode);
            using var newLogin = await anonymous.PostAsJsonAsync("/api/v1/auth/login",
                new { email = user.Email, password = "ChangedPass1!" });
            Assert.Equal(HttpStatusCode.NoContent, newLogin.StatusCode);
            cookies.Add(Assert.Single(newLogin.Headers.GetValues("Set-Cookie"),
                value => value.StartsWith("__Host-ShopZa.Session=", StringComparison.Ordinal)).Split(';')[0]);
        }
        finally
        {
            var options = factory.Services.GetRequiredService<IOptionsMonitor<CookieAuthenticationOptions>>()
                .Get(IdentityConstants.ApplicationScheme);
            foreach (var cookie in cookies)
            {
                var ticket = options.TicketDataFormat.Unprotect(cookie[(cookie.IndexOf('=') + 1)..]);
                var key = ticket?.Principal.FindFirst("Microsoft.AspNetCore.Authentication.Cookies-SessionId")?.Value;
                if (key is not null) await factory.Services.GetRequiredService<CustomerTicketStore>().RemoveAsync(key);
            }
            db.ChangeTracker.Clear();
            var existing = await users.FindByIdAsync(user.Id.ToString());
            if (existing is not null) Assert.True((await users.DeleteAsync(existing)).Succeeded);
        }
    }

    [PostgreSqlFact]
    public async Task CustomerCanUpdateOnlyTheirOwnProfileWithCsrfProtection()
    {
        using var factory = new ShopZaApiFactory(Environment.GetEnvironmentVariable("SHOPZA_TEST_CONNECTION")!);
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ShopZaDbContext>();
        await db.Database.MigrateAsync();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<ShopZaUser>>();
        var first = NewCustomer();
        var second = NewCustomer();
        foreach (var user in new[] { first, second })
        {
            Assert.True((await users.CreateAsync(user, "ValidPass1!")).Succeeded);
            Assert.True((await users.AddToRoleAsync(user, "Customer")).Succeeded);
        }
        string? cookie = null;
        try
        {
            using var client = factory.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost") });
            Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/v1/customers/profile")).StatusCode);
            await SetCsrfAsync(client);
            using var login = await client.PostAsJsonAsync("/api/v1/auth/login", new { email = first.Email, password = "ValidPass1!" });
            Assert.Equal(HttpStatusCode.NoContent, login.StatusCode);
            cookie = Assert.Single(login.Headers.GetValues("Set-Cookie"),
                value => value.StartsWith("__Host-ShopZa.Session=", StringComparison.Ordinal)).Split(';')[0];
            client.DefaultRequestHeaders.Remove("X-CSRF-TOKEN");
            var change = new { firstName = " Updated ", lastName = " Person ", phoneNumber = " 0123456789 ", userId = second.Id, email = second.Email };
            Assert.Equal(HttpStatusCode.BadRequest, (await client.PutAsJsonAsync("/api/v1/customers/profile", change)).StatusCode);
            await SetCsrfAsync(client);
            Assert.Equal(HttpStatusCode.BadRequest, (await client.PutAsJsonAsync("/api/v1/customers/profile",
                new { firstName = " ", lastName = "Person", phoneNumber = "0123456789" })).StatusCode);
            Assert.Equal(HttpStatusCode.BadRequest, (await client.PutAsJsonAsync("/api/v1/customers/profile",
                new { firstName = "Test", lastName = "Person", phoneNumber = "not a phone" })).StatusCode);
            Assert.Equal(HttpStatusCode.NoContent, (await client.PutAsJsonAsync("/api/v1/customers/profile", change)).StatusCode);
            using var result = await client.GetAsync("/api/v1/customers/profile");
            Assert.Equal(HttpStatusCode.OK, result.StatusCode);
            using var body = JsonDocument.Parse(await result.Content.ReadAsStringAsync());
            Assert.Equal("Updated", body.RootElement.GetProperty("firstName").GetString());
            Assert.Equal(first.Email, body.RootElement.GetProperty("email").GetString());
            db.ChangeTracker.Clear();
            var other = await db.Users.AsNoTracking().SingleAsync(user => user.Id == second.Id);
            Assert.Equal("Test", other.FirstName);
            await db.Users.Where(user => user.Id == first.Id)
                .ExecuteUpdateAsync(setters => setters.SetProperty(user => user.Status, "Suspended"));
            Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync("/api/v1/customers/profile")).StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden, (await client.PutAsJsonAsync("/api/v1/customers/profile", change)).StatusCode);
        }
        finally
        {
            if (cookie is not null)
            {
                var options = factory.Services.GetRequiredService<IOptionsMonitor<CookieAuthenticationOptions>>()
                    .Get(IdentityConstants.ApplicationScheme);
                var ticket = options.TicketDataFormat.Unprotect(cookie[(cookie.IndexOf('=') + 1)..]);
                var key = ticket?.Principal.FindFirst("Microsoft.AspNetCore.Authentication.Cookies-SessionId")?.Value;
                if (key is not null) await factory.Services.GetRequiredService<CustomerTicketStore>().RemoveAsync(key);
            }
            db.ChangeTracker.Clear();
            foreach (var id in new[] { first.Id, second.Id })
            {
                var user = await users.FindByIdAsync(id.ToString());
                if (user is not null) Assert.True((await users.DeleteAsync(user)).Succeeded);
            }
        }
    }

    private static ShopZaUser NewCustomer()
    {
        var email = $"profile-{Guid.NewGuid():N}@example.test";
        return new ShopZaUser
        {
            UserName = email, Email = email, EmailConfirmed = true, FirstName = "Test",
            LastName = "Customer", PhoneNumber = "0123456789", Status = "Active",
            CreatedAt = DateTimeOffset.UtcNow, UpdatedAt = DateTimeOffset.UtcNow
        };
    }

    private static async Task SetCsrfAsync(HttpClient client)
    {
        using var response = await client.GetAsync("/api/v1/auth/antiforgery");
        response.EnsureSuccessStatusCode();
        using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        client.DefaultRequestHeaders.Remove("X-CSRF-TOKEN");
        client.DefaultRequestHeaders.Add("X-CSRF-TOKEN", body.RootElement.GetProperty("token").GetString());
    }
}
