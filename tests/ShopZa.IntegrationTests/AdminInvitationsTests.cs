using System.Net;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using ShopZa.Api.Identity;
using ShopZa.Contracts.Identity;
using ShopZa.Infrastructure.Identity;
using ShopZa.Infrastructure.Persistence;

namespace ShopZa.IntegrationTests;

[Collection("PostgreSql")]
public sealed class AdminInvitationsTests
{
    [PostgreSqlFact]
    public async Task InvitationGrantsRoleOnlyAfterMfaAndRecoveryCodesAreSingleUse()
    {
        var blocklistPath = Path.GetTempFileName();
        await File.WriteAllTextAsync(blocklistPath,
            Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes("blocked-password"))));
        using var root = new ShopZaApiFactory(Environment.GetEnvironmentVariable("SHOPZA_TEST_CONNECTION")!);
        using var factory = InvitationFactory(root, blocklistPath);
        var (superId, superEmail, superKey) =
            await AdminSignInTests.CreateAdminAsync(factory, "SuperAdministrator");
        var inviteeEmail = $"invited-{Guid.NewGuid():N}@example.test";
        Guid? inviteeId = null;
        try
        {
            using var super = AdminSignInTests.Client(factory);
            await SignInAsync(super, superEmail, "AdminPassword1!", superKey);
            await AdminSignInTests.CsrfAsync(super);
            using var invitationResponse = await super.PostAsJsonAsync("/api/v1/admin/users/invitations",
                new AdminInvitationRequest(inviteeEmail, "Administrator", "Invite operations administrator"));
            Assert.Equal(HttpStatusCode.Accepted, invitationResponse.StatusCode);

            AdminInvitationMessage message;
            await using (var scope = factory.Services.CreateAsyncScope())
            {
                var db = scope.ServiceProvider.GetRequiredService<ShopZaDbContext>();
                var outbox = (await db.OutboxMessages
                    .Where(item => item.Type == AdminInvitationService.MessageType)
                    .OrderByDescending(item => item.CreatedAt)
                    .ToListAsync()).First(item => item.Payload.Contains(inviteeEmail));
                message = JsonSerializer.Deserialize<AdminInvitationMessage>(outbox.Payload)!;
                var provider = scope.ServiceProvider.GetRequiredService<IDataProtectionProvider>();
                var expiredToken = provider.CreateProtector(AdminInvitationService.ProtectionPurpose)
                    .Unprotect(message.ProtectedToken);

                await AdminSignInTests.CsrfAsync(super);
                using var enrollmentResponse = await super.PostAsJsonAsync(
                    "/api/v1/admin/auth/invitation/enrollment",
                    new AdminInvitationEnrollmentRequest(expiredToken, "Invitee", "Administrator", "InviteePassword1!"));
                Assert.Equal(HttpStatusCode.OK, enrollmentResponse.StatusCode);

                var firstPendingUser = await db.Users.Where(user => user.Email == inviteeEmail)
                    .Select(user => user.Id).SingleAsync();
                await db.AdminInvitations.Where(item => item.Id == message.InvitationId)
                    .ExecuteUpdateAsync(setters => setters.SetProperty(
                        item => item.ExpiresAt, DateTimeOffset.UtcNow.AddMinutes(-1)));
                await AdminSignInTests.CsrfAsync(super);
                using var expiredEnrollment = await super.PostAsJsonAsync(
                    "/api/v1/admin/auth/invitation/enrollment",
                    new AdminInvitationEnrollmentRequest(expiredToken, "Invitee", "Administrator", "InviteePassword1!"));
                Assert.Equal(HttpStatusCode.BadRequest, expiredEnrollment.StatusCode);
                await AdminSignInTests.CsrfAsync(super);
                using var renewedInvitation = await super.PostAsJsonAsync("/api/v1/admin/users/invitations",
                    new AdminInvitationRequest(inviteeEmail, "Administrator", "Renew expired invitation"));
                Assert.Equal(HttpStatusCode.Accepted, renewedInvitation.StatusCode);
                Assert.False(await db.Users.AnyAsync(user => user.Id == firstPendingUser));

                var renewedOutbox = (await db.OutboxMessages
                    .Where(item => item.Type == AdminInvitationService.MessageType)
                    .OrderByDescending(item => item.CreatedAt)
                    .ToListAsync()).First(item => item.Payload.Contains(inviteeEmail));
                message = JsonSerializer.Deserialize<AdminInvitationMessage>(renewedOutbox.Payload)!;
                var token = provider.CreateProtector(AdminInvitationService.ProtectionPurpose)
                    .Unprotect(message.ProtectedToken);
                await AdminSignInTests.CsrfAsync(super);
                using var staleEnrollment = await super.PostAsJsonAsync(
                    "/api/v1/admin/auth/invitation/enrollment",
                    new AdminInvitationEnrollmentRequest(expiredToken, "Invitee", "Administrator", "InviteePassword1!"));
                Assert.Equal(HttpStatusCode.BadRequest, staleEnrollment.StatusCode);
                await AdminSignInTests.CsrfAsync(super);
                using var restartedEnrollment = await super.PostAsJsonAsync(
                    "/api/v1/admin/auth/invitation/enrollment",
                    new AdminInvitationEnrollmentRequest(token, "Invitee", "Administrator", "InviteePassword1!"));
                Assert.Equal(HttpStatusCode.OK, restartedEnrollment.StatusCode);
                using var enrollment = JsonDocument.Parse(await restartedEnrollment.Content.ReadAsStringAsync());
                var authenticatorKey = enrollment.RootElement.GetProperty("authenticatorKey").GetString()!;
                var inviteeUserId = await db.Users.Where(user => user.Email == inviteeEmail)
                    .Select(user => user.Id).SingleAsync();
                inviteeId = inviteeUserId;
                var invitee = (await scope.ServiceProvider.GetRequiredService<UserManager<ShopZaUser>>()
                    .FindByIdAsync(inviteeUserId.ToString()))!;
                Assert.Empty(await scope.ServiceProvider.GetRequiredService<UserManager<ShopZaUser>>()
                    .GetRolesAsync(invitee));

                await AdminSignInTests.CsrfAsync(super);
                using var confirmationResponse = await super.PostAsJsonAsync(
                    "/api/v1/admin/auth/invitation/confirm",
                    new AdminInvitationConfirmationRequest(token, AdminBootstrapTests.CurrentCode(authenticatorKey)));
                Assert.Equal(HttpStatusCode.OK, confirmationResponse.StatusCode);
                using var confirmation = JsonDocument.Parse(await confirmationResponse.Content.ReadAsStringAsync());
                var recoveryCodes = confirmation.RootElement.GetProperty("recoveryCodes")
                    .EnumerateArray().Select(item => item.GetString()!).ToArray();
                Assert.Equal(10, recoveryCodes.Length);
                Assert.Equal(26, recoveryCodes[0].Length);
                Assert.Equal(["Administrator"], await scope.ServiceProvider
                    .GetRequiredService<UserManager<ShopZaUser>>().GetRolesAsync(invitee));

                using var inviteeClient = AdminSignInTests.Client(factory);
                await AdminSignInTests.CsrfAsync(inviteeClient);
                Assert.Equal(HttpStatusCode.NoContent, (await inviteeClient.PostAsJsonAsync(
                    "/api/v1/admin/auth/login", new LoginRequest(inviteeEmail, "InviteePassword1!"))).StatusCode);
                await AdminSignInTests.CsrfAsync(inviteeClient);
                Assert.Equal(HttpStatusCode.NoContent, (await inviteeClient.PostAsJsonAsync(
                    "/api/v1/admin/auth/verify", new AdminMfaRequest(recoveryCodes[0]))).StatusCode);
                await AdminSignInTests.CsrfAsync(inviteeClient);
                Assert.Equal(HttpStatusCode.NoContent,
                    (await inviteeClient.PostAsync("/api/v1/admin/auth/logout", null)).StatusCode);
                await AdminSignInTests.CsrfAsync(inviteeClient);
                Assert.Equal(HttpStatusCode.NoContent, (await inviteeClient.PostAsJsonAsync(
                    "/api/v1/admin/auth/login", new LoginRequest(inviteeEmail, "InviteePassword1!"))).StatusCode);
                await AdminSignInTests.CsrfAsync(inviteeClient);
                Assert.Equal(HttpStatusCode.Unauthorized, (await inviteeClient.PostAsJsonAsync(
                    "/api/v1/admin/auth/verify", new AdminMfaRequest(recoveryCodes[0]))).StatusCode);
            }
        }
        finally
        {
            if (inviteeId.HasValue)
                await AdminSignInTests.CleanupAsync(factory, inviteeId.Value, null);
            await AdminSignInTests.CleanupAsync(factory, superId, null);
            File.Delete(blocklistPath);
        }
    }

    [PostgreSqlFact]
    public async Task SuperAdminRecoveryInvalidatesSessionsAndRequiresPasswordAndNewAuthenticator()
    {
        var blocklistPath = Path.GetTempFileName();
        await File.WriteAllTextAsync(blocklistPath,
            Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes("blocked-password"))));
        using var root = new ShopZaApiFactory(Environment.GetEnvironmentVariable("SHOPZA_TEST_CONNECTION")!);
        using var factory = InvitationFactory(root, blocklistPath);
        var (superId, superEmail, superKey) =
            await AdminSignInTests.CreateAdminAsync(factory, "SuperAdministrator");
        var (adminId, adminEmail, adminKey) = await AdminSignInTests.CreateAdminAsync(factory);
        try
        {
            using var super = AdminSignInTests.Client(factory);
            using var target = AdminSignInTests.Client(factory);
            await SignInAsync(super, superEmail, "AdminPassword1!", superKey);
            await SignInAsync(target, adminEmail, "AdminPassword1!", adminKey);

            await AdminSignInTests.CsrfAsync(super);
            using var recoveryResponse = await super.PostAsJsonAsync(
                $"/api/v1/admin/users/{adminId}/mfa-recovery",
                new AdminAccessChangeRequest("Authenticator device was replaced"));
            Assert.Equal(HttpStatusCode.Accepted, recoveryResponse.StatusCode);
            Assert.Equal(HttpStatusCode.Unauthorized,
                (await target.GetAsync("/api/v1/admin/auth/session")).StatusCode);

            string token;
            await using (var scope = factory.Services.CreateAsyncScope())
            {
                var db = scope.ServiceProvider.GetRequiredService<ShopZaDbContext>();
                var outbox = (await db.OutboxMessages
                    .Where(item => item.Type == AdminInvitationService.MessageType)
                    .OrderByDescending(item => item.CreatedAt)
                    .ToListAsync()).First(item => item.Payload.Contains(adminEmail));
                var message = JsonSerializer.Deserialize<AdminInvitationMessage>(outbox.Payload)!;
                var provider = scope.ServiceProvider.GetRequiredService<IDataProtectionProvider>();
                token = provider.CreateProtector(AdminInvitationService.ProtectionPurpose)
                    .Unprotect(message.ProtectedToken);
            }

            await AdminSignInTests.CsrfAsync(super);
            using var enrollmentResponse = await super.PostAsJsonAsync(
                "/api/v1/admin/auth/invitation/enrollment",
                new AdminInvitationEnrollmentRequest(token, "Test", "Admin", "AdminPassword1!"));
            Assert.Equal(HttpStatusCode.OK, enrollmentResponse.StatusCode);
            using var enrollment = JsonDocument.Parse(await enrollmentResponse.Content.ReadAsStringAsync());
            var newAuthenticatorKey = enrollment.RootElement.GetProperty("authenticatorKey").GetString()!;
            await AdminSignInTests.CsrfAsync(super);
            using var confirmationResponse = await super.PostAsJsonAsync(
                "/api/v1/admin/auth/invitation/confirm",
                new AdminInvitationConfirmationRequest(token, AdminBootstrapTests.CurrentCode(newAuthenticatorKey)));
            Assert.Equal(HttpStatusCode.OK, confirmationResponse.StatusCode);

            using var replacementSession = AdminSignInTests.Client(factory);
            await SignInAsync(replacementSession, adminEmail, "AdminPassword1!", newAuthenticatorKey, 1);
            Assert.Equal(HttpStatusCode.NoContent,
                (await replacementSession.GetAsync("/api/v1/admin/auth/session")).StatusCode);
            await AdminSignInTests.CsrfAsync(replacementSession);
            Assert.Equal(HttpStatusCode.NoContent,
                (await replacementSession.PostAsync("/api/v1/admin/auth/logout", null)).StatusCode);

            await using var verify = factory.Services.CreateAsyncScope();
            var users = verify.ServiceProvider.GetRequiredService<UserManager<ShopZaUser>>();
            var restored = (await users.FindByIdAsync(adminId.ToString()))!;
            Assert.True(restored.TwoFactorEnabled);
            Assert.False(restored.AdminAccessDisabled);
            Assert.Equal(["Administrator"], await users.GetRolesAsync(restored));
            Assert.True(await verify.ServiceProvider.GetRequiredService<ShopZaDbContext>()
                .AdminSecurityEvents.AnyAsync(item => item.ActorId == superId && item.TargetId == adminId &&
                    item.Event == "AdministratorMfaRecoveryRequested" &&
                    item.Reason == "Authenticator device was replaced"));
        }
        finally
        {
            await AdminSignInTests.CleanupAsync(factory, adminId, null);
            await AdminSignInTests.CleanupAsync(factory, superId, null);
            File.Delete(blocklistPath);
        }
    }

    private static WebApplicationFactory<Program> InvitationFactory(ShopZaApiFactory root, string blocklistPath) =>
        AdminSignInTests.EnabledFactory(root).WithWebHostBuilder(builder =>
            builder.ConfigureAppConfiguration((_, configuration) => configuration.AddInMemoryCollection(
                new Dictionary<string, string?>
                {
                    ["AdminInvitations:Enabled"] = "true",
                    ["AdminInvitations:Origin"] = "https://admin.example.test",
                    ["AdminInvitations:LifetimeHours"] = "48",
                    ["AdminInvitations:MinimumPasswordLength"] = "12",
                    ["AdminInvitations:BlockedPasswordHashesPath"] = blocklistPath,
                    ["Email:Smtp:Host"] = "127.0.0.1",
                    ["Email:Smtp:From"] = "noreply@example.test",
                    ["Email:Smtp:Port"] = "1",
                    ["Email:Smtp:EnableSsl"] = "true"
                })));

    private static async Task SignInAsync(HttpClient client, string email, string password, string key,
        int stepOffset = 0)
    {
        await AdminSignInTests.CsrfAsync(client);
        Assert.Equal(HttpStatusCode.NoContent, (await client.PostAsJsonAsync(
            "/api/v1/admin/auth/login", new LoginRequest(email, password))).StatusCode);
        await AdminSignInTests.CsrfAsync(client);
        Assert.Equal(HttpStatusCode.NoContent, (await client.PostAsJsonAsync(
            "/api/v1/admin/auth/verify",
            new AdminMfaRequest(AdminBootstrapTests.CurrentCode(key, stepOffset)))).StatusCode);
    }
}
