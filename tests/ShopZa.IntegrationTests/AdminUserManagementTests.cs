using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using ShopZa.Application.Identity;
using ShopZa.Contracts.Identity;
using ShopZa.Infrastructure.Identity;
using ShopZa.Infrastructure.Persistence;

namespace ShopZa.IntegrationTests;

[Collection("PostgreSql")]
public sealed class AdminUserManagementTests
{
    [PostgreSqlFact]
    public async Task OnlySuperAdminCanChangeAccessAndOldSessionsStayRevoked()
    {
        using var root = new ShopZaApiFactory(Environment.GetEnvironmentVariable("SHOPZA_TEST_CONNECTION")!);
        using var factory = AdminSignInTests.EnabledFactory(root);
        var (superId, superEmail, superKey) = await AdminSignInTests.CreateAdminAsync(factory, "SuperAdministrator");
        var (adminId, adminEmail, adminKey) = await AdminSignInTests.CreateAdminAsync(factory);
        string? superCookie = null;
        string? adminCookie = null;
        try
        {
            using var super = AdminSignInTests.Client(factory);
            using var admin = AdminSignInTests.Client(factory);
            superCookie = await SignInAsync(super, superEmail, superKey);
            adminCookie = await SignInAsync(admin, adminEmail, adminKey);

            using var list = await admin.GetAsync("/api/v1/admin/users");
            Assert.Equal(HttpStatusCode.OK, list.StatusCode);
            using var body = JsonDocument.Parse(await list.Content.ReadAsStringAsync());
            Assert.False(body.RootElement.GetProperty("canManage").GetBoolean());
            Assert.Contains(body.RootElement.GetProperty("users").EnumerateArray(),
                user => user.GetProperty("id").GetGuid() == adminId);
            await AdminSignInTests.CsrfAsync(admin);
            Assert.Equal(HttpStatusCode.Forbidden, (await admin.PostAsJsonAsync(
                $"/api/v1/admin/users/{superId}/disable", new AdminAccessChangeRequest("A valid audit reason"))).StatusCode);
            await AdminSignInTests.CsrfAsync(super);
            Assert.Equal(HttpStatusCode.Conflict, (await super.PostAsJsonAsync(
                $"/api/v1/admin/users/{superId}/disable", new AdminAccessChangeRequest("A valid audit reason"))).StatusCode);
            Assert.Equal(HttpStatusCode.BadRequest, (await super.PostAsJsonAsync(
                $"/api/v1/admin/users/{adminId}/disable", new AdminAccessChangeRequest("short"))).StatusCode);

            super.DefaultRequestHeaders.Remove("X-CSRF-TOKEN");
            Assert.Equal(HttpStatusCode.BadRequest, (await super.PostAsJsonAsync(
                $"/api/v1/admin/users/{adminId}/disable", new AdminAccessChangeRequest("A valid audit reason"))).StatusCode);
            await AdminSignInTests.CsrfAsync(super);
            Assert.Equal(HttpStatusCode.NoContent, (await super.PostAsJsonAsync(
                $"/api/v1/admin/users/{adminId}/disable", new AdminAccessChangeRequest("A valid audit reason"))).StatusCode);
            Assert.Equal(HttpStatusCode.Unauthorized, (await admin.GetAsync("/api/v1/admin/auth/session")).StatusCode);

            await AdminSignInTests.CsrfAsync(super);
            Assert.Equal(HttpStatusCode.NoContent, (await super.PostAsJsonAsync(
                $"/api/v1/admin/users/{adminId}/enable", new AdminAccessChangeRequest("Restoring admin access"))).StatusCode);
            using (var replay = AdminSignInTests.Client(factory, adminCookie))
                Assert.Equal(HttpStatusCode.Unauthorized, (await replay.GetAsync("/api/v1/admin/auth/session")).StatusCode);
            await using var scope = factory.Services.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<ShopZaDbContext>();
            var user = await db.Users.AsNoTracking().SingleAsync(item => item.Id == adminId);
            Assert.Equal("Active", user.Status);
            Assert.False(user.AdminAccessDisabled);
            Assert.Equal(2, user.AdminAccessVersion);
            Assert.True(await db.AdminSecurityEvents.AnyAsync(item => item.ActorId == adminId &&
                item.Event == "AdministratorUsersViewed"));
            Assert.True(await db.AdminSecurityEvents.AnyAsync(item => item.ActorId == superId &&
                item.TargetId == adminId && item.Event == "AdministratorAccessDisabled" &&
                item.Reason == "A valid audit reason"));
        }
        finally
        {
            await AdminSignInTests.CleanupAsync(factory, adminId, adminCookie);
            await AdminSignInTests.CleanupAsync(factory, superId, superCookie);
        }
    }

    [PostgreSqlFact]
    public async Task ConcurrentSuperAdminsCannotDisableEachOther()
    {
        using var root = new ShopZaApiFactory(Environment.GetEnvironmentVariable("SHOPZA_TEST_CONNECTION")!);
        using var factory = AdminSignInTests.EnabledFactory(root);
        var (firstId, _, _) = await AdminSignInTests.CreateAdminAsync(factory, "SuperAdministrator");
        var (secondId, _, _) = await AdminSignInTests.CreateAdminAsync(factory, "SuperAdministrator");
        try
        {
            await using var firstScope = factory.Services.CreateAsyncScope();
            await using var secondScope = factory.Services.CreateAsyncScope();
            var firstUsers = firstScope.ServiceProvider.GetRequiredService<UserManager<ShopZaUser>>();
            var secondUsers = secondScope.ServiceProvider.GetRequiredService<UserManager<ShopZaUser>>();
            var first = (await firstUsers.FindByIdAsync(firstId.ToString()))!;
            var second = (await secondUsers.FindByIdAsync(secondId.ToString()))!;
            var firstService = firstScope.ServiceProvider.GetRequiredService<IAdminUserManagementService>();
            var secondService = secondScope.ServiceProvider.GetRequiredService<IAdminUserManagementService>();
            var results = await Task.WhenAll(
                firstService.SetDisabledAsync(firstId, first.SecurityStamp!, first.AdminAccessVersion,
                    secondId, true, "Valid security reason", CancellationToken.None),
                secondService.SetDisabledAsync(secondId, second.SecurityStamp!, second.AdminAccessVersion,
                    firstId, true, "Valid security reason", CancellationToken.None));
            Assert.Single(results, result => result == AdminAccessChangeResult.Success);
            Assert.Single(results, result => result == AdminAccessChangeResult.Forbidden);
        }
        finally
        {
            await AdminSignInTests.CleanupAsync(factory, firstId, null);
            await AdminSignInTests.CleanupAsync(factory, secondId, null);
        }
    }

    private static async Task<string> SignInAsync(HttpClient client, string email, string key)
    {
        await AdminSignInTests.CsrfAsync(client);
        Assert.Equal(HttpStatusCode.NoContent, (await client.PostAsJsonAsync(
            "/api/v1/admin/auth/login", new LoginRequest(email, "AdminPassword1!"))).StatusCode);
        await AdminSignInTests.CsrfAsync(client);
        using var response = await client.PostAsJsonAsync(
            "/api/v1/admin/auth/verify", new AdminMfaRequest(AdminBootstrapTests.CurrentCode(key)));
        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        return Assert.Single(response.Headers.GetValues("Set-Cookie"),
            cookie => cookie.StartsWith("__Host-ShopZa.AdminSession=", StringComparison.Ordinal)).Split(';')[0];
    }
}
