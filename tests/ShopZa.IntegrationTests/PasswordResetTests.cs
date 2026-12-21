using System.Buffers.Text;
using System.Net;
using System.Net.Http.Json;
using System.Net.Mail;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using ShopZa.Api.Identity;
using ShopZa.Application.Identity;
using ShopZa.Infrastructure.Identity;
using ShopZa.Infrastructure.Persistence;

namespace ShopZa.IntegrationTests;

[Collection("PostgreSql")]
public sealed class PasswordResetTests
{
    [PostgreSqlFact]
    public async Task ResetIsPrivateSingleUseAndRevokesExistingSessions()
    {
        var sender = new CapturingResetSender();
        using var factory = new ShopZaApiFactory(Environment.GetEnvironmentVariable("SHOPZA_TEST_CONNECTION")!)
            .WithWebHostBuilder(builder => builder.ConfigureServices(services =>
            {
                services.RemoveAll<IPasswordResetEmailSender>();
                services.AddSingleton<IPasswordResetEmailSender>(sender);
            }));
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ShopZaDbContext>();
        await db.Database.MigrateAsync();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<ShopZaUser>>();
        var email = $"reset-{Guid.NewGuid():N}@example.test";
        var user = NewCustomer(email);
        Assert.True((await users.CreateAsync(user, "ValidPass1!")).Succeeded);
        Assert.True((await users.AddToRoleAsync(user, "Customer")).Succeeded);
        var unverified = NewCustomer($"unverified-reset-{Guid.NewGuid():N}@example.test");
        unverified.EmailConfirmed = false;
        Assert.True((await users.CreateAsync(unverified, "ValidPass1!")).Succeeded);
        Assert.True((await users.AddToRoleAsync(unverified, "Customer")).Succeeded);
        var cookies = new List<string>();
        try
        {
            using var first = NewClient(factory);
            using var second = NewClient(factory);
            using var anonymous = NewClient(factory);
            using var withoutCsrf = await anonymous.PostAsJsonAsync("/api/v1/auth/forgot-password", new { email });
            Assert.Equal(HttpStatusCode.BadRequest, withoutCsrf.StatusCode);

            foreach (var client in new[] { first, second })
            {
                await SetCsrfAsync(client);
                using var login = await client.PostAsJsonAsync("/api/v1/auth/login", new { email, password = "ValidPass1!" });
                Assert.Equal(HttpStatusCode.NoContent, login.StatusCode);
                cookies.Add(Assert.Single(login.Headers.GetValues("Set-Cookie"),
                    value => value.StartsWith("__Host-ShopZa.Session=", StringComparison.Ordinal)).Split(';')[0]);
            }
            await SetCsrfAsync(anonymous);
            using var known = await anonymous.PostAsJsonAsync("/api/v1/auth/forgot-password", new { email });
            using var unknown = await anonymous.PostAsJsonAsync("/api/v1/auth/forgot-password",
                new { email = $"missing-{Guid.NewGuid():N}@example.test" });
            using var notVerified = await anonymous.PostAsJsonAsync("/api/v1/auth/forgot-password",
                new { email = unverified.Email });
            Assert.Equal(HttpStatusCode.Accepted, known.StatusCode);
            Assert.Equal(known.StatusCode, unknown.StatusCode);
            Assert.Equal(await known.Content.ReadAsStringAsync(), await unknown.Content.ReadAsStringAsync());
            Assert.Equal(known.StatusCode, notVerified.StatusCode);
            Assert.Equal(await known.Content.ReadAsStringAsync(), await notVerified.Content.ReadAsStringAsync());
            Assert.False(await db.OutboxMessages.AnyAsync(message =>
                message.Type == PasswordResetService.MessageType &&
                EF.Functions.JsonContains(message.Payload, JsonSerializer.Serialize(new { UserId = unverified.Id }))));
            await sender.FirstFailure.Task.WaitAsync(TimeSpan.FromSeconds(30));
            var message = await db.OutboxMessages.AsNoTracking().SingleAsync(message =>
                message.Type == PasswordResetService.MessageType &&
                EF.Functions.JsonContains(message.Payload, JsonSerializer.Serialize(new { UserId = user.Id })));
            Assert.DoesNotContain(email, message.Payload);
            Assert.Contains("ProtectedToken", message.Payload);
            Assert.Null(message.ProcessedAt);
            await db.OutboxMessages.Where(item => item.Id == message.Id).ExecuteUpdateAsync(setters =>
                setters.SetProperty(item => item.NextAttemptAt, DateTimeOffset.UtcNow.AddSeconds(-1)));
            var link = new Uri(await sender.Link.Task.WaitAsync(TimeSpan.FromSeconds(30)));
            Assert.Equal("/reset-password", link.AbsolutePath);
            Assert.Empty(link.Query);
            var parts = Microsoft.AspNetCore.WebUtilities.QueryHelpers.ParseQuery("?" + link.Fragment[1..]);
            var token = parts["token"].ToString();
            Assert.Equal(user.Id.ToString("N"), parts["id"].ToString());
            var linkUserId = parts["id"].ToString();

            using var noCsrfReset = NewClient(factory);
            using var noCsrfResponse = await noCsrfReset.PostAsJsonAsync("/api/v1/auth/reset-password",
                new { userId = user.Id, token, password = "ChangedPass1!" });
            Assert.Equal(HttpStatusCode.BadRequest, noCsrfResponse.StatusCode);
            using var wrongUser = await anonymous.PostAsJsonAsync("/api/v1/auth/reset-password",
                new { userId = unverified.Id, token, password = "ChangedPass1!" });
            Assert.Equal(HttpStatusCode.BadRequest, wrongUser.StatusCode);
            using var weak = await anonymous.PostAsJsonAsync("/api/v1/auth/reset-password",
                new { userId = linkUserId, token, password = "password" });
            Assert.Equal(HttpStatusCode.UnprocessableEntity, weak.StatusCode);
            var attempts = await Task.WhenAll(Enumerable.Range(0, 2).Select(_ =>
                anonymous.PostAsJsonAsync("/api/v1/auth/reset-password",
                    new { userId = linkUserId, token, password = "ChangedPass1!" })));
            try
            {
                Assert.Single(attempts, response => response.StatusCode == HttpStatusCode.NoContent);
                Assert.Single(attempts, response => response.StatusCode == HttpStatusCode.BadRequest);
            }
            finally
            {
                foreach (var attempt in attempts) attempt.Dispose();
            }
            foreach (var client in new[] { first, second })
            {
                using var revoked = await client.GetAsync("/api/v1/auth/session");
                Assert.Equal(HttpStatusCode.Unauthorized, revoked.StatusCode);
            }
            using var replay = await anonymous.PostAsJsonAsync("/api/v1/auth/reset-password",
                new { userId = user.Id, token, password = "AnotherPass1!" });
            Assert.Equal(HttpStatusCode.BadRequest, replay.StatusCode);
            using var oldLogin = await anonymous.PostAsJsonAsync("/api/v1/auth/login", new { email, password = "ValidPass1!" });
            Assert.Equal(HttpStatusCode.Unauthorized, oldLogin.StatusCode);
            using var newLogin = await anonymous.PostAsJsonAsync("/api/v1/auth/login", new { email, password = "ChangedPass1!" });
            Assert.Equal(HttpStatusCode.NoContent, newLogin.StatusCode);
            cookies.Add(Assert.Single(newLogin.Headers.GetValues("Set-Cookie"),
                value => value.StartsWith("__Host-ShopZa.Session=", StringComparison.Ordinal)).Split(';')[0]);
        }
        finally
        {
            var cookieOptions = factory.Services.GetRequiredService<IOptionsMonitor<CookieAuthenticationOptions>>()
                .Get(IdentityConstants.ApplicationScheme);
            var store = factory.Services.GetRequiredService<CustomerTicketStore>();
            foreach (var cookie in cookies)
            {
                var ticket = cookieOptions.TicketDataFormat.Unprotect(cookie[(cookie.IndexOf('=') + 1)..]);
                var key = ticket?.Principal.FindFirst("Microsoft.AspNetCore.Authentication.Cookies-SessionId")?.Value;
                if (key is not null) await store.RemoveAsync(key);
            }
            await db.OutboxMessages.Where(message => message.Type == PasswordResetService.MessageType &&
                EF.Functions.JsonContains(message.Payload, JsonSerializer.Serialize(new { UserId = user.Id }))).ExecuteDeleteAsync();
            db.ChangeTracker.Clear();
            var stored = await users.FindByIdAsync(user.Id.ToString());
            if (stored is not null) Assert.True((await users.DeleteAsync(stored)).Succeeded);
            var storedUnverified = await users.FindByIdAsync(unverified.Id.ToString());
            if (storedUnverified is not null) Assert.True((await users.DeleteAsync(storedUnverified)).Succeeded);
        }
    }

    [PostgreSqlFact]
    public async Task ExpiredResetTokenIsRejected()
    {
        using var factory = new ShopZaApiFactory(Environment.GetEnvironmentVariable("SHOPZA_TEST_CONNECTION")!)
            .WithWebHostBuilder(builder => builder.ConfigureServices(services =>
            {
                services.PostConfigure<PasswordResetTokenOptions>(options => options.TokenLifespan = TimeSpan.FromMilliseconds(50));
                var worker = services.Single(descriptor => descriptor.ImplementationType == typeof(PasswordResetOutboxWorker));
                services.Remove(worker);
            }));
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ShopZaDbContext>();
        await db.Database.MigrateAsync();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<ShopZaUser>>();
        var user = NewCustomer($"expired-{Guid.NewGuid():N}@example.test");
        Assert.True((await users.CreateAsync(user, "ValidPass1!")).Succeeded);
        Assert.True((await users.AddToRoleAsync(user, "Customer")).Succeeded);
        try
        {
            var token = Base64Url.EncodeToString(Encoding.UTF8.GetBytes(await users.GeneratePasswordResetTokenAsync(user)));
            await Task.Delay(150);
            using var client = NewClient(factory);
            await SetCsrfAsync(client);
            using var response = await client.PostAsJsonAsync("/api/v1/auth/reset-password",
                new { userId = user.Id, token, password = "ChangedPass1!" });
            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
            Assert.True(await users.CheckPasswordAsync(user, "ValidPass1!"));
        }
        finally
        {
            var stored = await users.FindByIdAsync(user.Id.ToString());
            if (stored is not null) Assert.True((await users.DeleteAsync(stored)).Succeeded);
        }
    }

    private static ShopZaUser NewCustomer(string email) => new()
    {
        UserName = email, Email = email, EmailConfirmed = true, FirstName = "Test",
        LastName = "Customer", Status = "Active", CreatedAt = DateTimeOffset.UtcNow, UpdatedAt = DateTimeOffset.UtcNow
    };

    private static HttpClient NewClient(Microsoft.AspNetCore.Mvc.Testing.WebApplicationFactory<Program> factory) =>
        factory.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost") });

    private static async Task SetCsrfAsync(HttpClient client)
    {
        using var response = await client.GetAsync("/api/v1/auth/antiforgery");
        response.EnsureSuccessStatusCode();
        using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        client.DefaultRequestHeaders.Remove("X-CSRF-TOKEN");
        client.DefaultRequestHeaders.Add("X-CSRF-TOKEN", body.RootElement.GetProperty("token").GetString());
    }

    private sealed class CapturingResetSender : IPasswordResetEmailSender
    {
        public TaskCompletionSource<string> Link { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public TaskCompletionSource FirstFailure { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        private int attempts;

        public Task SendAsync(string email, string link, CancellationToken cancellationToken)
        {
            if (Interlocked.Increment(ref attempts) == 1)
            {
                FirstFailure.TrySetResult();
                throw new SmtpException("Simulated delivery failure");
            }
            Link.TrySetResult(link);
            return Task.CompletedTask;
        }
    }
}
