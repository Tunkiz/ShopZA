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
public sealed class VendorRoleRequestTests
{
    [PostgreSqlFact]
    public async Task VerifiedCustomerCanRequestOnlyTheirOwnVendorRoleWithoutReceivingIt()
    {
        using var factory = new ShopZaApiFactory(Environment.GetEnvironmentVariable("SHOPZA_TEST_CONNECTION")!);
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ShopZaDbContext>();
        await db.Database.MigrateAsync();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<ShopZaUser>>();
        var first = NewCustomer();
        var second = NewCustomer();
        Assert.True((await users.CreateAsync(first, "ValidPass1!")).Succeeded);
        Assert.True((await users.AddToRoleAsync(first, "Customer")).Succeeded);
        Assert.True((await users.CreateAsync(second, "ValidPass1!")).Succeeded);
        Assert.True((await users.AddToRoleAsync(second, "Customer")).Succeeded);
        string? cookie = null;
        try
        {
            using var client = factory.CreateClient(new WebApplicationFactoryClientOptions
            {
                BaseAddress = new Uri("https://localhost")
            });
            using var anonymous = await client.PostAsync("/api/v1/auth/vendor-role-request", null);
            Assert.Equal(HttpStatusCode.Unauthorized, anonymous.StatusCode);

            await SetCsrfAsync(client);
            using var login = await client.PostAsJsonAsync("/api/v1/auth/login",
                new { email = first.Email, password = "ValidPass1!" });
            Assert.Equal(HttpStatusCode.NoContent, login.StatusCode);
            cookie = Assert.Single(login.Headers.GetValues("Set-Cookie"),
                value => value.StartsWith("__Host-ShopZa.Session=", StringComparison.Ordinal)).Split(';')[0];
            client.DefaultRequestHeaders.Remove("X-CSRF-TOKEN");
            using var missingCsrf = await client.PostAsync("/api/v1/auth/vendor-role-request", null);
            Assert.Equal(HttpStatusCode.BadRequest, missingCsrf.StatusCode);
            await SetCsrfAsync(client);

            var requests = await Task.WhenAll(Enumerable.Range(0, 5).Select(_ =>
                client.PostAsJsonAsync("/api/v1/auth/vendor-role-request", new { userId = second.Id })));
            try
            {
                Assert.All(requests, response => Assert.Equal(HttpStatusCode.Accepted, response.StatusCode));
            }
            finally
            {
                foreach (var response in requests) response.Dispose();
            }
            var request = await db.VendorRoleRequests.AsNoTracking().SingleAsync(item => item.UserId == first.Id);
            Assert.Equal("Pending", request.Status);
            Assert.False(await db.VendorRoleRequests.AnyAsync(item => item.UserId == second.Id));
            Assert.Equal(new[] { "Customer" }, await users.GetRolesAsync(first));
            Assert.True(await db.Roles.AnyAsync(role => role.NormalizedName == "VENDOR"));
            using var session = await client.GetAsync("/api/v1/auth/session");
            Assert.Equal(HttpStatusCode.NoContent, session.StatusCode);

            await db.Users.Where(user => user.Id == first.Id)
                .ExecuteUpdateAsync(setters => setters.SetProperty(user => user.Status, "Suspended"));
            using var suspended = await client.PostAsync("/api/v1/auth/vendor-role-request", null);
            Assert.Equal(HttpStatusCode.Forbidden, suspended.StatusCode);
            await db.Users.Where(user => user.Id == first.Id)
                .ExecuteUpdateAsync(setters => setters
                    .SetProperty(user => user.Status, "Active")
                    .SetProperty(user => user.EmailConfirmed, false));
            using var unverified = await client.PostAsync("/api/v1/auth/vendor-role-request", null);
            Assert.Equal(HttpStatusCode.Forbidden, unverified.StatusCode);
            Assert.Equal(1, await db.VendorRoleRequests.CountAsync(item => item.UserId == first.Id));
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
        var email = $"vendor-request-{Guid.NewGuid():N}@example.test";
        return new ShopZaUser
        {
            UserName = email, Email = email, EmailConfirmed = true, FirstName = "Test",
            LastName = "Customer", Status = "Active", CreatedAt = DateTimeOffset.UtcNow, UpdatedAt = DateTimeOffset.UtcNow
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
