using System.Net;
using System.Net.Http.Json;
using System.Net.Mail;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using Microsoft.AspNetCore.Identity;
using ShopZa.Api.Identity;
using ShopZa.Application.Identity;
using ShopZa.Contracts.Identity;
using ShopZa.Infrastructure.Identity;
using ShopZa.Infrastructure.Persistence;

namespace ShopZa.IntegrationTests;

[Collection("PostgreSql")]
public sealed class RegistrationTests
{
    [PostgreSqlFact]
    public async Task CustomerRegistrationQueuesAndVerifiesEmail()
    {
        var connectionString = Environment.GetEnvironmentVariable("SHOPZA_TEST_CONNECTION")!;
        var options = new DbContextOptionsBuilder<ShopZaDbContext>().UseNpgsql(connectionString).Options;
        await using var db = new ShopZaDbContext(options);
        await db.Database.MigrateAsync();
        var email = $"test-{Guid.NewGuid():N}@example.test";
        var sender = new CapturingSender(email);
        var testSmtp = Environment.GetEnvironmentVariable("SHOPZA_TEST_SMTP") == "true";
        using var factory = new ShopZaApiFactory(connectionString).WithWebHostBuilder(builder =>
            builder.ConfigureServices(services =>
            {
                services.RemoveAll<IVerificationEmailSender>();
                services.AddSingleton<IVerificationEmailSender>(provider =>
                {
                    if (testSmtp)
                        sender.Inner = new SmtpVerificationEmailSender(
                            provider.GetRequiredService<IConfiguration>(), provider.GetRequiredService<IHostEnvironment>());
                    return sender;
                });
            }));
        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions
        {
            BaseAddress = new Uri("https://localhost")
        });
        var request = new RegisterCustomerRequest("Test", "Customer", email, "0123456789", "ValidPass1!");
        Guid? userId = null;
        try
        {
            using var withoutCsrf = await client.PostAsJsonAsync("/api/v1/auth/register", request);
            Assert.Equal(HttpStatusCode.BadRequest, withoutCsrf.StatusCode);

            using var csrfResponse = await client.GetAsync("/api/v1/auth/antiforgery");
            csrfResponse.EnsureSuccessStatusCode();
            using var csrf = JsonDocument.Parse(await csrfResponse.Content.ReadAsStringAsync());
            client.DefaultRequestHeaders.Add("X-CSRF-TOKEN", csrf.RootElement.GetProperty("token").GetString());

            using var weakPassword = await client.PostAsJsonAsync("/api/v1/auth/register",
                request with { Email = $"weak-{email}", Password = "password" });
            Assert.Equal(HttpStatusCode.BadRequest, weakPassword.StatusCode);

            var responses = await Task.WhenAll(
                client.PostAsJsonAsync("/api/v1/auth/register", request),
                client.PostAsJsonAsync("/api/v1/auth/register", request));
            foreach (var response in responses)
            {
                using (response)
                    Assert.Equal(HttpStatusCode.Accepted, response.StatusCode);
            }
            var user = await db.Users.AsNoTracking().SingleAsync(user => user.Email == email);
            userId = user.Id;
            Assert.False(user.EmailConfirmed);
            Assert.NotNull(user.PasswordHash);
            Assert.NotEqual(request.Password, user.PasswordHash);
            Assert.True(await db.UserRoles.Join(db.Roles, membership => membership.RoleId, role => role.Id,
                (membership, role) => new { membership.UserId, role.Name })
                .AnyAsync(membership => membership.UserId == user.Id && membership.Name == "Customer"));

            await sender.FirstFailure.Task.WaitAsync(TimeSpan.FromSeconds(30));
            OutboxMessage? pending = null;
            for (var i = 0; i < 50; i++)
            {
                var messages = await db.OutboxMessages.AsNoTracking().ToListAsync();
                pending = messages.SingleOrDefault(message => message.Payload.Contains(user.Id.ToString()));
                if (pending?.Attempts == 1)
                    break;
                await Task.Delay(100);
            }
            Assert.NotNull(pending);
            Assert.Equal(1, pending.Attempts);
            Assert.Null(pending.ProcessedAt);
            Assert.True(pending.NextAttemptAt > DateTimeOffset.UtcNow);
            await db.OutboxMessages.Where(message => message.Id == pending.Id)
                .ExecuteUpdateAsync(setters => setters.SetProperty(
                    message => message.NextAttemptAt, DateTimeOffset.UtcNow.AddSeconds(-1)));

            var delivered = await sender.Delivery.Task.WaitAsync(TimeSpan.FromSeconds(30));
            Assert.Matches("^[0-9]{12}$", delivered);
            Assert.Equal(sender.FirstCode, delivered);
            if (testSmtp)
            {
                using var inbox = new HttpClient();
                using var messages = await inbox.GetFromJsonAsync<JsonDocument>("http://127.0.0.1:8025/api/v1/messages");
                var deliveredMessage = Assert.Single(messages!.RootElement.GetProperty("messages").EnumerateArray(),
                    message => message.ToString().Contains(email, StringComparison.Ordinal));
                var body = deliveredMessage.ToString();
                Assert.Contains("Verification code:", body, StringComparison.Ordinal);
                Assert.Equal(1, body.Split("Verification code:", StringSplitOptions.None).Length - 1);
                Assert.DoesNotContain("User ID:", body, StringComparison.Ordinal);
            }
            using var malformed = await client.PostAsJsonAsync("/api/v1/auth/verify-email",
                new { token = "malformed-code" });
            Assert.Equal(HttpStatusCode.BadRequest, malformed.StatusCode);
            using var malformedCombined = await client.PostAsJsonAsync("/api/v1/auth/verify-email",
                new { token = EmailVerificationCode.Create(user.Id, "not-base64url") });
            Assert.Equal(HttpStatusCode.BadRequest, malformedCombined.StatusCode);
            using var invalid = await client.PostAsJsonAsync("/api/v1/auth/verify-email",
                new VerifyEmailRequest(user.Id, "invalid"));
            Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);
            using var mismatch = await client.PostAsJsonAsync("/api/v1/auth/verify-email",
                new VerifyEmailRequest(Guid.NewGuid(), delivered));
            Assert.Equal(HttpStatusCode.BadRequest, mismatch.StatusCode);
            using var verified = await client.PostAsJsonAsync("/api/v1/auth/verify-email",
                new { token = delivered });
            Assert.Equal(HttpStatusCode.NoContent, verified.StatusCode);
            Assert.True((await db.Users.AsNoTracking().SingleAsync(u => u.Id == user.Id)).EmailConfirmed);

            using var replay = await client.PostAsJsonAsync("/api/v1/auth/verify-email",
                new { token = delivered });
            Assert.Equal(HttpStatusCode.BadRequest, replay.StatusCode);
            using var duplicate = await client.PostAsJsonAsync("/api/v1/auth/register",
                request with { Email = request.Email.ToUpperInvariant() });
            Assert.Equal(HttpStatusCode.Accepted, duplicate.StatusCode);
            Assert.Equal(1, await db.Users.CountAsync(u => u.NormalizedEmail == email.ToUpperInvariant()));
            var outbox = await db.OutboxMessages.ToListAsync();
            Assert.Single(outbox, message => message.Payload.Contains(user.Id.ToString()));
            for (var i = 0; i < 2; i++)
            {
                using var allowed = await client.PostAsJsonAsync("/api/v1/auth/register", request);
                Assert.Equal(HttpStatusCode.Accepted, allowed.StatusCode);
            }
            using var throttled = await client.PostAsJsonAsync("/api/v1/auth/register", request);
            Assert.Equal(HttpStatusCode.TooManyRequests, throttled.StatusCode);
        }
        finally
        {
            factory.Dispose();
            var user = await db.Users.SingleOrDefaultAsync(u => u.Email == email);
            if (user is not null)
            {
                var id = userId ?? user.Id;
                var messages = await db.OutboxMessages.ToListAsync();
                db.OutboxMessages.RemoveRange(messages.Where(message => message.Payload.Contains(id.ToString())));
                db.Users.Remove(user);
                await db.SaveChangesAsync();
            }
        }
    }

    [PostgreSqlFact]
    public async Task LegacyUserIdAndTokenVerificationRequestRemainsSupported()
    {
        var connectionString = Environment.GetEnvironmentVariable("SHOPZA_TEST_CONNECTION")!;
        var options = new DbContextOptionsBuilder<ShopZaDbContext>().UseNpgsql(connectionString).Options;
        await using var db = new ShopZaDbContext(options);
        await db.Database.MigrateAsync();
        var email = $"legacy-{Guid.NewGuid():N}@example.test";
        using var factory = new ShopZaApiFactory(connectionString);
        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions
        {
            BaseAddress = new Uri("https://localhost")
        });
        using var scope = factory.Services.CreateScope();
        Guid? userId = null;
        try
        {
            var userManager = scope.ServiceProvider.GetRequiredService<UserManager<ShopZaUser>>();
            var user = new ShopZaUser
            {
                UserName = email,
                Email = email,
                FirstName = "Legacy",
                LastName = "Customer",
                PhoneNumber = "0123456789",
                Status = "Active",
                CreatedAt = DateTimeOffset.UtcNow,
                UpdatedAt = DateTimeOffset.UtcNow
            };
            var created = await userManager.CreateAsync(user, "ValidPass1!");
            Assert.True(created.Succeeded);
            userId = user.Id;
            var identityToken = await userManager.GenerateEmailConfirmationTokenAsync(user);
            var legacyToken = System.Buffers.Text.Base64Url.EncodeToString(System.Text.Encoding.UTF8.GetBytes(identityToken));

            using var csrfResponse = await client.GetAsync("/api/v1/auth/antiforgery");
            csrfResponse.EnsureSuccessStatusCode();
            using var csrf = JsonDocument.Parse(await csrfResponse.Content.ReadAsStringAsync());
            client.DefaultRequestHeaders.Add("X-CSRF-TOKEN", csrf.RootElement.GetProperty("token").GetString());

            using var verified = await client.PostAsJsonAsync("/api/v1/auth/verify-email",
                new VerifyEmailRequest(user.Id, legacyToken));
            Assert.Equal(HttpStatusCode.NoContent, verified.StatusCode);
            Assert.True((await db.Users.AsNoTracking().SingleAsync(u => u.Id == user.Id)).EmailConfirmed);

            using var replay = await client.PostAsJsonAsync("/api/v1/auth/verify-email",
                new VerifyEmailRequest(user.Id, legacyToken));
            Assert.Equal(HttpStatusCode.BadRequest, replay.StatusCode);
        }
        finally
        {
            factory.Dispose();
            var user = await db.Users.SingleOrDefaultAsync(u => u.Email == email);
            if (user is not null)
            {
                db.Users.Remove(user);
                await db.SaveChangesAsync();
            }
        }
    }

    [PostgreSqlFact]
    public async Task AuthenticationEndpointsLimitRequestsByIp()
    {
        var connectionString = Environment.GetEnvironmentVariable("SHOPZA_TEST_CONNECTION")!;
        using var factory = new ShopZaApiFactory(connectionString);
        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions
        {
            BaseAddress = new Uri("https://localhost")
        });
        for (var i = 0; i < 30; i++)
        {
            using var response = await client.GetAsync("/api/v1/auth/antiforgery");
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        }
        using var limited = await client.GetAsync("/api/v1/auth/antiforgery");
        Assert.Equal(HttpStatusCode.TooManyRequests, limited.StatusCode);
        Assert.Equal("application/problem+json", limited.Content.Headers.ContentType?.MediaType);
    }

    private sealed class CapturingSender(string expectedEmail) : IVerificationEmailSender
    {
        public IVerificationEmailSender? Inner { get; set; }
        public TaskCompletionSource FirstFailure { get; } =
            new(TaskCreationOptions.RunContinuationsAsynchronously);
        public TaskCompletionSource<string> Delivery { get; } =
            new(TaskCreationOptions.RunContinuationsAsynchronously);
        public string? FirstCode { get; private set; }
        private int _attempts;

        public async Task SendAsync(string email, string verificationCode, CancellationToken cancellationToken)
        {
            if (email != expectedEmail)
                throw new InvalidOperationException("The test sender received an unexpected message.");
            if (Interlocked.Increment(ref _attempts) == 1)
            {
                FirstCode = verificationCode;
                FirstFailure.TrySetResult();
                throw new SmtpException("Simulated delivery failure.");
            }
            if (Inner is not null)
                await Inner.SendAsync(email, verificationCode, cancellationToken);
            Delivery.TrySetResult(verificationCode);
        }
    }
}
