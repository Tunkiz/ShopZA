using System.Net;
using System.Net.Http.Json;
using System.Net.Mail;
using System.Text.Json;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using ShopZa.Api.Identity;
using ShopZa.Application.Identity;
using ShopZa.Contracts.Identity;
using ShopZa.Infrastructure.Identity;
using ShopZa.Infrastructure.Persistence;

namespace ShopZa.IntegrationTests;

[Collection("PostgreSql")]
public sealed class ResendVerificationTests
{
    private const string Path = "/api/v1/auth/resend-verification";

    [PostgreSqlFact]
    public async Task ResponsesCsrfConcurrencyAndCooldownAreAccountIndependent()
    {
        var connection = Environment.GetEnvironmentVariable("SHOPZA_TEST_CONNECTION")!;
        using var first = WithoutWorker(connection);
        using var second = WithoutWorker(connection);
        using var scope = first.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ShopZaDbContext>();
        await db.Database.MigrateAsync();
        await db.VerificationRateLimits.Where(x => x.Id == 2).ExecuteDeleteAsync();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<ShopZaUser>>();
        var pending = NewUser();
        var confirmed = NewUser();
        var missingEmail = $"missing-{Guid.NewGuid():N}@example.test";
        confirmed.EmailConfirmed = true;
        Assert.True((await users.CreateAsync(pending, "ValidPass1!")).Succeeded);
        Assert.True((await users.CreateAsync(confirmed, "ValidPass1!")).Succeeded);
        try
        {
            using var client = first.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost") });
            using var otherClient = second.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost") });
            using var noCsrf = await client.PostAsJsonAsync(Path, new { email = pending.Email });
            Assert.Equal(HttpStatusCode.BadRequest, noCsrf.StatusCode);
            await AddCsrf(client);
            await AddCsrf(otherClient);
            using var invalid = await client.PostAsJsonAsync(Path, new { email = "not-an-email" });
            Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);
            Assert.Equal("application/problem+json", invalid.Content.Headers.ContentType?.MediaType);

            var requests = Enumerable.Range(0, 10).Select(i =>
                (i % 2 == 0 ? client : otherClient).PostAsJsonAsync(Path,
                    new { email = i % 2 == 0 ? pending.Email : pending.Email!.ToUpperInvariant() }));
            var responses = await Task.WhenAll(requests);
            var acceptedBodies = new List<string>();
            var limitedBodies = new List<string>();
            foreach (var response in responses)
            {
                using (response)
                {
                    Assert.NotNull(response.Headers.RetryAfter?.Delta);
                    if (response.StatusCode == HttpStatusCode.Accepted)
                        acceptedBodies.Add(await response.Content.ReadAsStringAsync());
                    else
                    {
                        Assert.Equal(HttpStatusCode.TooManyRequests, response.StatusCode);
                        limitedBodies.Add(await response.Content.ReadAsStringAsync());
                    }
                }
            }
            Assert.Single(acceptedBodies);
            Assert.Equal(9, limitedBodies.Count);
            using var missing = await client.PostAsJsonAsync(Path, new { email = missingEmail });
            using var verified = await client.PostAsJsonAsync(Path, new { email = confirmed.Email });
            Assert.Equal(HttpStatusCode.Accepted, missing.StatusCode);
            Assert.Equal(HttpStatusCode.Accepted, verified.StatusCode);
            Assert.Equal(TimeSpan.FromSeconds(60), missing.Headers.RetryAfter?.Delta);
            Assert.Equal(TimeSpan.FromSeconds(60), verified.Headers.RetryAfter?.Delta);
            Assert.Equal(acceptedBodies[0], await missing.Content.ReadAsStringAsync());
            Assert.Equal(acceptedBodies[0], await verified.Content.ReadAsStringAsync());
            using var missingAgain = await otherClient.PostAsJsonAsync(Path, new { email = missingEmail });
            using var confirmedAgain = await otherClient.PostAsJsonAsync(Path, new { email = confirmed.Email });
            Assert.Equal(HttpStatusCode.TooManyRequests, missingAgain.StatusCode);
            Assert.Equal(HttpStatusCode.TooManyRequests, confirmedAgain.StatusCode);
            Assert.Equal(ProblemTitle(limitedBodies[0]), ProblemTitle(await missingAgain.Content.ReadAsStringAsync()));
            Assert.Equal(ProblemTitle(limitedBodies[0]), ProblemTitle(await confirmedAgain.Content.ReadAsStringAsync()));

            var messages = await Messages(db, pending.Id);
            var message = Assert.Single(messages);
            Assert.Empty(await Messages(db, confirmed.Id));
            Assert.DoesNotContain(pending.Email!, message.Payload);
            using var cooldown = await otherClient.PostAsJsonAsync(Path, new { email = pending.Email });
            Assert.Equal(HttpStatusCode.TooManyRequests, cooldown.StatusCode);
            Assert.Single(await Messages(db, pending.Id));
            await ExpireCooldown(db, scope.ServiceProvider, pending.Email!);
            using var afterCooldown = await client.PostAsJsonAsync(Path, new { email = pending.Email });
            Assert.Equal(HttpStatusCode.Accepted, afterCooldown.StatusCode);
            Assert.Single(await Messages(db, pending.Id));
            await db.OutboxMessages.Where(x => x.Id == message.Id).ExecuteUpdateAsync(s =>
                s.SetProperty(x => x.ProcessedAt, DateTimeOffset.UtcNow));
            await ExpireCooldown(db, scope.ServiceProvider, pending.Email!);
            using var afterDelivery = await client.PostAsJsonAsync(Path, new { email = pending.Email });
            Assert.Equal(HttpStatusCode.Accepted, afterDelivery.StatusCode);
            Assert.Equal(2, (await Messages(db, pending.Id)).Count);

            await db.VerificationRateLimits.Where(x => x.Id == 2).ExecuteUpdateAsync(s => s
                .SetProperty(x => x.Attempts, 30).SetProperty(x => x.WindowStart, DateTimeOffset.UtcNow));
            using var limited = await otherClient.PostAsJsonAsync(Path, new { email = confirmed.Email });
            Assert.Equal(HttpStatusCode.TooManyRequests, limited.StatusCode);
            Assert.Equal("application/problem+json", limited.Content.Headers.ContentType?.MediaType);
            await db.VerificationRateLimits.Where(x => x.Id == 2).ExecuteUpdateAsync(s =>
                s.SetProperty(x => x.WindowStart, DateTimeOffset.UtcNow.AddMinutes(-2)));
            await ExpireCooldown(db, scope.ServiceProvider, confirmed.Email!);
            using var reset = await client.PostAsJsonAsync(Path, new { email = confirmed.Email });
            Assert.Equal(HttpStatusCode.Accepted, reset.StatusCode);
        }
        finally
        {
            await Cleanup(db, scope.ServiceProvider, [pending.Email!, confirmed.Email!, missingEmail], pending.Id, confirmed.Id);
        }
    }

    [PostgreSqlTheory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task DeliveryReusesLiveCodeOrReplacesExpiredCodeAndRetries(bool expired)
    {
        var connection = Environment.GetEnvironmentVariable("SHOPZA_TEST_CONNECTION")!;
        using var setup = WithoutWorker(connection);
        using var scope = setup.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ShopZaDbContext>();
        await db.Database.MigrateAsync();
        await db.VerificationRateLimits.Where(x => x.Id == 2).ExecuteDeleteAsync();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<ShopZaUser>>();
        var codes = scope.ServiceProvider.GetRequiredService<NumericVerificationCodes>();
        var user = NewUser();
        Assert.True((await users.CreateAsync(user, "ValidPass1!")).Succeeded);
        const string original = "000000012345";
        try
        {
            db.EmailVerifications.Add(new EmailVerification
            {
                UserId = user.Id, CodeHash = codes.Hash(original), ProtectedCode = codes.Protect(original),
                ExpiresAt = DateTimeOffset.UtcNow.AddMinutes(expired ? -1 : 10)
            });
            await db.SaveChangesAsync();
            using var client = setup.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost") });
            await AddCsrf(client);
            using var response = await client.PostAsJsonAsync(Path, new { email = user.Email });
            Assert.Equal(HttpStatusCode.Accepted, response.StatusCode);

            var sender = new RetrySender(user.Email!);
            using var worker = new ShopZaApiFactory(connection).WithWebHostBuilder(builder =>
                builder.ConfigureServices(services =>
                {
                    services.RemoveAll<IVerificationEmailSender>();
                    services.AddSingleton<IVerificationEmailSender>(sender);
                }));
            _ = worker.Services;
            var firstCode = await sender.Failed.Task.WaitAsync(TimeSpan.FromSeconds(35));
            var message = Assert.Single(await Messages(db, user.Id));
            for (var i = 0; i < 50 && message.Attempts == 0; i++)
            {
                await Task.Delay(100);
                message = Assert.Single(await Messages(db, user.Id));
            }

            Assert.Equal(1, message.Attempts);
            await ExpireCooldown(db, scope.ServiceProvider, user.Email!);
            using var pendingRetry = await client.PostAsJsonAsync(Path, new { email = user.Email });
            Assert.Equal(HttpStatusCode.Accepted, pendingRetry.StatusCode);
            Assert.Single(await Messages(db, user.Id));
            await db.OutboxMessages.Where(x => x.Id == message.Id).ExecuteUpdateAsync(s =>
                s.SetProperty(x => x.NextAttemptAt, DateTimeOffset.UtcNow.AddSeconds(-1)));
            var delivered = await sender.Delivered.Task.WaitAsync(TimeSpan.FromSeconds(35));
            Assert.Equal(firstCode, delivered);
            Assert.Matches("^[0-9]{12}$", delivered);
            if (expired)
                Assert.NotEqual(original, delivered);
            else
                Assert.Equal(original, delivered);
            var stored = await db.EmailVerifications.AsNoTracking().SingleAsync(x => x.UserId == user.Id);
            Assert.DoesNotContain(delivered, stored.CodeHash);
            Assert.DoesNotContain(delivered, stored.ProtectedCode);
            Assert.DoesNotContain(delivered, message.Payload);
            db.ChangeTracker.Clear();
            var registration = scope.ServiceProvider.GetRequiredService<IRegistrationService>();
            Assert.True(await registration.VerifyEmailAsync(new VerifyEmailRequest(null, delivered)));
        }
        finally
        {
            await Cleanup(db, scope.ServiceProvider, [user.Email!], user.Id);
        }
    }

    [PostgreSqlFact]
    public async Task LegacyAccountGetsCodeAndVerificationBeforeRetrySuppressesDelivery()
    {
        var connection = Environment.GetEnvironmentVariable("SHOPZA_TEST_CONNECTION")!;
        using var setup = WithoutWorker(connection);
        using var scope = setup.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ShopZaDbContext>();
        await db.Database.MigrateAsync();
        await db.VerificationRateLimits.Where(x => x.Id == 2).ExecuteDeleteAsync();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<ShopZaUser>>();
        var user = NewUser();
        Assert.True((await users.CreateAsync(user, "ValidPass1!")).Succeeded);
        try
        {
            using var client = setup.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost") });
            await AddCsrf(client);
            using var response = await client.PostAsJsonAsync(Path, new { email = user.Email });
            Assert.Equal(HttpStatusCode.Accepted, response.StatusCode);
            var sender = new RetrySender(user.Email!);
            using var worker = new ShopZaApiFactory(connection).WithWebHostBuilder(builder =>
                builder.ConfigureServices(services =>
                {
                    services.RemoveAll<IVerificationEmailSender>();
                    services.AddSingleton<IVerificationEmailSender>(sender);
                }));
            _ = worker.Services;
            var code = await sender.Failed.Task.WaitAsync(TimeSpan.FromSeconds(35));
            var message = Assert.Single(await Messages(db, user.Id));
            for (var i = 0; i < 50 && message.Attempts == 0; i++)
            {
                await Task.Delay(100);
                message = Assert.Single(await Messages(db, user.Id));
            }
            Assert.Equal(1, message.Attempts);
            var registration = scope.ServiceProvider.GetRequiredService<IRegistrationService>();
            Assert.True(await registration.VerifyEmailAsync(new VerifyEmailRequest(null, code)));
            await db.OutboxMessages.Where(x => x.Id == message.Id).ExecuteUpdateAsync(s =>
                s.SetProperty(x => x.NextAttemptAt, DateTimeOffset.UtcNow.AddSeconds(-1)));
            for (var i = 0; i < 200 && message.ProcessedAt is null; i++)
            {
                await Task.Delay(100);
                message = Assert.Single(await Messages(db, user.Id));
            }
            Assert.NotNull(message.ProcessedAt);
            Assert.False(sender.Delivered.Task.IsCompleted);
        }
        finally
        {
            await Cleanup(db, scope.ServiceProvider, [user.Email!], user.Id);
        }
    }

    [PostgreSqlFact]
    public async Task ResendRacingVerificationNeverDeliversAfterConfirmation()
    {
        var connection = Environment.GetEnvironmentVariable("SHOPZA_TEST_CONNECTION")!;
        using var setup = WithoutWorker(connection);
        using var scope = setup.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ShopZaDbContext>();
        await db.Database.MigrateAsync();
        await db.VerificationRateLimits.Where(x => x.Id == 2).ExecuteDeleteAsync();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<ShopZaUser>>();
        var codes = scope.ServiceProvider.GetRequiredService<NumericVerificationCodes>();
        var user = NewUser();
        Assert.True((await users.CreateAsync(user, "ValidPass1!")).Succeeded);
        var code = NumericVerificationCodes.Generate();
        try
        {
            db.EmailVerifications.Add(new EmailVerification
            {
                UserId = user.Id, CodeHash = codes.Hash(code), ProtectedCode = codes.Protect(code),
                ExpiresAt = DateTimeOffset.UtcNow.AddMinutes(15)
            });
            await db.SaveChangesAsync();
            using var client = setup.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost") });
            await AddCsrf(client);
            var resend = client.PostAsJsonAsync(Path, new { email = user.Email });
            var verify = client.PostAsJsonAsync("/api/v1/auth/verify-email", new { token = code });
            using var resendResponse = await resend;
            using var verifyResponse = await verify;
            Assert.Equal(HttpStatusCode.Accepted, resendResponse.StatusCode);
            Assert.Equal(HttpStatusCode.NoContent, verifyResponse.StatusCode);
            Assert.True((await db.Users.AsNoTracking().SingleAsync(x => x.Id == user.Id)).EmailConfirmed);
            var messages = await Messages(db, user.Id);
            if (messages.Count > 0)
            {
                var sender = new RetrySender(user.Email!);
                using var worker = new ShopZaApiFactory(connection).WithWebHostBuilder(builder =>
                    builder.ConfigureServices(services =>
                    {
                        services.RemoveAll<IVerificationEmailSender>();
                        services.AddSingleton<IVerificationEmailSender>(sender);
                    }));
                _ = worker.Services;
                for (var i = 0; i < 200 && messages[0].ProcessedAt is null; i++)
                {
                    await Task.Delay(100);
                    messages = await Messages(db, user.Id);
                }
                Assert.NotNull(Assert.Single(messages).ProcessedAt);
                Assert.False(sender.Failed.Task.IsCompleted);
            }
        }
        finally
        {
            await Cleanup(db, scope.ServiceProvider, [user.Email!], user.Id);
        }
    }

    private static WebApplicationFactory<Program> WithoutWorker(string connection) =>
        new ShopZaApiFactory(connection).WithWebHostBuilder(builder => builder.ConfigureServices(services =>
        {
            var worker = services.Single(x => x.ServiceType == typeof(IHostedService) &&
                x.ImplementationType == typeof(VerificationOutboxWorker));
            services.Remove(worker);
        }));

    private static ShopZaUser NewUser()
    {
        var email = $"resend-{Guid.NewGuid():N}@example.test";
        return new ShopZaUser
        {
            UserName = email, Email = email, FirstName = "Test", LastName = "Customer",
            Status = "Active", CreatedAt = DateTimeOffset.UtcNow, UpdatedAt = DateTimeOffset.UtcNow
        };
    }

    private static async Task AddCsrf(HttpClient client)
    {
        using var response = await client.GetAsync("/api/v1/auth/antiforgery");
        response.EnsureSuccessStatusCode();
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        client.DefaultRequestHeaders.Add("X-CSRF-TOKEN", json.RootElement.GetProperty("token").GetString());
    }

    private static string? ProblemTitle(string json)
    {
        using var document = JsonDocument.Parse(json);
        return document.RootElement.GetProperty("title").GetString();
    }

    private static async Task<List<OutboxMessage>> Messages(ShopZaDbContext db, Guid id) =>
        (await db.OutboxMessages.AsNoTracking().ToListAsync()).Where(x => x.Payload.Contains(id.ToString())).ToList();

    private static string EmailKey(IServiceProvider services, string email) =>
        services.GetRequiredService<NumericVerificationCodes>().HashEmail(
            services.GetRequiredService<ILookupNormalizer>().NormalizeEmail(email)!);

    private static async Task ExpireCooldown(ShopZaDbContext db, IServiceProvider services, string email)
    {
        var key = EmailKey(services, email);
        await db.VerificationResendCooldowns.Where(x => x.EmailKey == key).ExecuteUpdateAsync(s =>
            s.SetProperty(x => x.NextAllowedAt, DateTimeOffset.UtcNow.AddSeconds(-1)));
    }

    private static async Task Cleanup(ShopZaDbContext db, IServiceProvider services, string[] emails, params Guid[] ids)
    {
        var messages = await db.OutboxMessages.ToListAsync();
        db.OutboxMessages.RemoveRange(messages.Where(x => ids.Any(id => x.Payload.Contains(id.ToString()))));
        await db.SaveChangesAsync();
        await db.Users.Where(x => ids.Contains(x.Id)).ExecuteDeleteAsync();
        await db.VerificationRateLimits.Where(x => x.Id == 2).ExecuteDeleteAsync();
        var keys = emails.Select(email => EmailKey(services, email)).ToArray();
        await db.VerificationResendCooldowns.Where(x => keys.Contains(x.EmailKey)).ExecuteDeleteAsync();
    }

    private sealed class RetrySender(string email) : IVerificationEmailSender
    {
        public TaskCompletionSource<string> Failed { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public TaskCompletionSource<string> Delivered { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        private int attempts;

        public Task SendAsync(string recipient, string verificationCode, CancellationToken cancellationToken)
        {
            Assert.Equal(email, recipient);
            if (Interlocked.Increment(ref attempts) == 1)
            {
                Failed.TrySetResult(verificationCode);
                throw new SmtpException("Simulated failure");
            }
            Delivered.TrySetResult(verificationCode);
            return Task.CompletedTask;
        }
    }
}
