using System.Buffers.Text;
using System.Text;
using System.Text.Json;
using System.Net;
using System.Net.Http.Json;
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
public sealed class NumericVerificationTests
{
    [PostgreSqlFact]
    public async Task HttpLeadingZerosWorkAcrossInstancesAndGlobalLimitIsEnforced()
    {
        var connection = Environment.GetEnvironmentVariable("SHOPZA_TEST_CONNECTION")!;
        using var first = new ShopZaApiFactory(connection);
        using var scope = first.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ShopZaDbContext>();
        await db.Database.MigrateAsync();
        await db.VerificationRateLimits.ExecuteDeleteAsync();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<ShopZaUser>>();
        var codes = scope.ServiceProvider.GetRequiredService<NumericVerificationCodes>();
        var user = NewUser();
        Assert.True((await users.CreateAsync(user, "ValidPass1!")).Succeeded);
        const string token = "000000012345";
        try
        {
            var stored = new EmailVerification
            {
                UserId = user.Id, CodeHash = codes.Hash(token), ProtectedCode = codes.Protect(token),
                ExpiresAt = DateTimeOffset.UtcNow.AddMinutes(15)
            };
            Assert.DoesNotContain(token, stored.CodeHash);
            Assert.DoesNotContain(token, stored.ProtectedCode);
            db.EmailVerifications.Add(stored);
            await db.SaveChangesAsync();

            using var second = new ShopZaApiFactory(connection);
            using var client = second.CreateClient(new WebApplicationFactoryClientOptions
            {
                BaseAddress = new Uri("https://localhost")
            });
            using var csrfResponse = await client.GetAsync("/api/v1/auth/antiforgery");
            using var csrf = JsonDocument.Parse(await csrfResponse.Content.ReadAsStringAsync());
            client.DefaultRequestHeaders.Add("X-CSRF-TOKEN", csrf.RootElement.GetProperty("token").GetString());
            using var response = await client.PostAsJsonAsync("/api/v1/auth/verify-email", new { token });
            Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);

            await db.VerificationRateLimits.ExecuteUpdateAsync(s => s
                .SetProperty(row => row.Attempts, 60)
                .SetProperty(row => row.WindowStart, DateTimeOffset.UtcNow));
            using var limited = await client.PostAsJsonAsync("/api/v1/auth/verify-email", new { token });
            Assert.Equal(HttpStatusCode.TooManyRequests, limited.StatusCode);
        }
        finally
        {
            await db.Users.Where(u => u.Id == user.Id).ExecuteDeleteAsync();
            await db.VerificationRateLimits.ExecuteDeleteAsync();
        }
    }

    [PostgreSqlFact]
    public async Task LeadingZeroExpiryCollisionAndConcurrentReplay()
    {
        var connection = Environment.GetEnvironmentVariable("SHOPZA_TEST_CONNECTION")!;
        using var factory = new ShopZaApiFactory(connection);
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ShopZaDbContext>();
        await db.Database.MigrateAsync();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<ShopZaUser>>();
        var codes = scope.ServiceProvider.GetRequiredService<NumericVerificationCodes>();
        var user = NewUser();
        var other = NewUser();
        Assert.True((await users.CreateAsync(user, "ValidPass1!")).Succeeded);
        Assert.True((await users.CreateAsync(other, "ValidPass1!")).Succeeded);
        const string token = "000123456789";
        try
        {
            db.EmailVerifications.Add(new EmailVerification
            {
                UserId = user.Id, CodeHash = codes.Hash(token), ProtectedCode = codes.Protect(token),
                ExpiresAt = DateTimeOffset.UtcNow.AddSeconds(-1)
            });
            await db.SaveChangesAsync();
            var service = scope.ServiceProvider.GetRequiredService<IRegistrationService>();
            Assert.False(await service.VerifyEmailAsync(new VerifyEmailRequest(null, token)));
            Assert.False(await service.VerifyEmailAsync(new VerifyEmailRequest(null, "000123456788")));

            var stored = await db.EmailVerifications.SingleAsync(code => code.UserId == user.Id);
            stored.ExpiresAt = DateTimeOffset.UtcNow.AddHours(1);
            await db.SaveChangesAsync();
            using (var collisionScope = factory.Services.CreateScope())
            {
                var collisionDb = collisionScope.ServiceProvider.GetRequiredService<ShopZaDbContext>();
                collisionDb.EmailVerifications.Add(new EmailVerification
                {
                    UserId = other.Id, CodeHash = codes.Hash(token), ProtectedCode = codes.Protect(token),
                    ExpiresAt = DateTimeOffset.UtcNow.AddHours(1)
                });
                await Assert.ThrowsAsync<DbUpdateException>(() => collisionDb.SaveChangesAsync());
            }
            Assert.False(await service.VerifyEmailAsync(new VerifyEmailRequest(other.Id, token)));
            using var secondScope = factory.Services.CreateScope();
            var secondService = secondScope.ServiceProvider.GetRequiredService<IRegistrationService>();
            var results = await Task.WhenAll(
                service.VerifyEmailAsync(new VerifyEmailRequest(null, token)),
                secondService.VerifyEmailAsync(new VerifyEmailRequest(null, token)));
            Assert.Single(results, value => value);
            Assert.Single(results, value => !value);
            Assert.False(await service.VerifyEmailAsync(new VerifyEmailRequest(null, token)));
            Assert.True((await db.Users.AsNoTracking().SingleAsync(u => u.Id == user.Id)).EmailConfirmed);
        }
        finally
        {
            await db.Users.Where(u => u.Id == user.Id || u.Id == other.Id).ExecuteDeleteAsync();
        }
    }

    [PostgreSqlFact]
    public async Task CombinedLegacyTokenRemainsValid()
    {
        using var factory = new ShopZaApiFactory(Environment.GetEnvironmentVariable("SHOPZA_TEST_CONNECTION")!);
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ShopZaDbContext>();
        await db.Database.MigrateAsync();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<ShopZaUser>>();
        var user = NewUser();
        Assert.True((await users.CreateAsync(user, "ValidPass1!")).Succeeded);
        try
        {
            var token = await users.GenerateEmailConfirmationTokenAsync(user);
            var combined = EmailVerificationCode.Create(user.Id, Base64Url.EncodeToString(Encoding.UTF8.GetBytes(token)));
            using var client = factory.CreateClient(new WebApplicationFactoryClientOptions
            {
                BaseAddress = new Uri("https://localhost")
            });
            using var csrfResponse = await client.GetAsync("/api/v1/auth/antiforgery");
            using var csrf = JsonDocument.Parse(await csrfResponse.Content.ReadAsStringAsync());
            client.DefaultRequestHeaders.Add("X-CSRF-TOKEN", csrf.RootElement.GetProperty("token").GetString());
            using var verified = await client.PostAsJsonAsync("/api/v1/auth/verify-email", new { token = combined });
            Assert.Equal(HttpStatusCode.NoContent, verified.StatusCode);
            using var replay = await client.PostAsJsonAsync("/api/v1/auth/verify-email", new { token = combined });
            Assert.Equal(HttpStatusCode.BadRequest, replay.StatusCode);
        }
        finally
        {
            await db.Users.Where(u => u.Id == user.Id).ExecuteDeleteAsync();
        }
    }

    [PostgreSqlFact]
    public async Task GuessLimitIsSharedAcrossInstancesAndResets()
    {
        var connection = Environment.GetEnvironmentVariable("SHOPZA_TEST_CONNECTION")!;
        using var first = new ShopZaApiFactory(connection);
        using var second = new ShopZaApiFactory(connection);
        using var firstScope = first.Services.CreateScope();
        using var secondScope = second.Services.CreateScope();
        var db = firstScope.ServiceProvider.GetRequiredService<ShopZaDbContext>();
        await db.Database.MigrateAsync();
        await db.VerificationRateLimits.ExecuteDeleteAsync();
        try
        {
            var limiter1 = firstScope.ServiceProvider.GetRequiredService<VerificationGuessLimiter>();
            var limiter2 = secondScope.ServiceProvider.GetRequiredService<VerificationGuessLimiter>();
            for (var i = 0; i < 60; i++)
                Assert.True(await (i % 2 == 0 ? limiter1 : limiter2).AcquireAsync(CancellationToken.None));
            Assert.False(await limiter2.AcquireAsync(CancellationToken.None));
            await db.VerificationRateLimits.ExecuteUpdateAsync(s => s.SetProperty(
                row => row.WindowStart, DateTimeOffset.UtcNow.AddMinutes(-2)));
            Assert.True(await limiter1.AcquireAsync(CancellationToken.None));
        }
        finally
        {
            await db.VerificationRateLimits.ExecuteDeleteAsync();
        }
    }

    private static ShopZaUser NewUser()
    {
        var email = $"numeric-{Guid.NewGuid():N}@example.test";
        return new ShopZaUser
        {
            UserName = email, Email = email, FirstName = "Test", LastName = "Customer",
            Status = "Active", CreatedAt = DateTimeOffset.UtcNow, UpdatedAt = DateTimeOffset.UtcNow
        };
    }
}
