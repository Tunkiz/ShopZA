using System.Security.Cryptography;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using ShopZa.Application.Identity;
using ShopZa.Infrastructure.Identity;
using ShopZa.Infrastructure.Persistence;

namespace ShopZa.IntegrationTests;

[Collection("PostgreSql")]
public sealed class AdminBootstrapTests
{
    [PostgreSqlFact]
    public async Task BootstrapRequiresSecretAndAuthenticatorAndCanOnlySucceedOnce()
    {
        var secretBytes = RandomNumberGenerator.GetBytes(32);
        var secret = Convert.ToBase64String(secretBytes);
        var hash = Convert.ToBase64String(SHA256.HashData(secretBytes));
        using var root = new ShopZaApiFactory(Environment.GetEnvironmentVariable("SHOPZA_TEST_CONNECTION")!);
        using var factory = root.WithWebHostBuilder(builder => builder.ConfigureAppConfiguration((_, config) =>
            config.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["AdminBootstrap:SecretHash"] = hash,
                ["AdminBootstrap:MinimumPasswordLength"] = "12"
            })));
        var email = $"bootstrap-{Guid.NewGuid():N}@example.test";
        var request = new AdminBootstrapRequest(email, "Test", "Administrator", "LongPassword1!");
        Guid? userId = null;
        try
        {
            await using (var setup = factory.Services.CreateAsyncScope())
            {
                var db = setup.ServiceProvider.GetRequiredService<ShopZaDbContext>();
                await db.Database.MigrateAsync();
                Assert.False(await db.AdminBootstraps.AnyAsync(), "The dedicated test database already has a bootstrap marker.");
            }

            var callbackInvoked = false;
            await Assert.ThrowsAsync<InvalidOperationException>(() => CreateAsync(factory, request,
                Convert.ToBase64String(RandomNumberGenerator.GetBytes(32)), _ =>
                {
                    callbackInvoked = true;
                    return Task.FromResult("000000");
                }));
            Assert.False(callbackInvoked);
            await Assert.ThrowsAsync<InvalidOperationException>(() =>
                CreateAsync(factory, request with { Password = new string('A', 129) + "a1!" }, secret,
                    _ => throw new InvalidOperationException("Authenticator callback should not run.")));
            await Assert.ThrowsAsync<InvalidOperationException>(() =>
                CreateAsync(factory, request with { Password = "Short1!" }, secret,
                    _ => throw new InvalidOperationException("Authenticator callback should not run.")));
            await Assert.ThrowsAsync<InvalidOperationException>(() =>
                CreateAsync(factory, request, secret, _ => Task.FromResult("not-a-code")));

            await using (var check = factory.Services.CreateAsyncScope())
            {
                var db = check.ServiceProvider.GetRequiredService<ShopZaDbContext>();
                Assert.False(await db.Users.AnyAsync(user => user.Email == email));
                Assert.False(await db.AdminBootstraps.AnyAsync());
            }

            string? authenticatorKey = null;
            Task? competingAttempt = null;
            var recoveryCodes = await CreateAsync(factory, request, secret, async key =>
            {
                authenticatorKey = key;
                competingAttempt = CreateAsync(factory, request with { Email = $"second-{email}" }, secret,
                    _ => throw new InvalidOperationException("Authenticator callback should not run."));
                await using var check = factory.Services.CreateAsyncScope();
                var db = check.ServiceProvider.GetRequiredService<ShopZaDbContext>();
                Assert.False(await db.Users.AnyAsync(user => user.Email == email));
                Assert.False(await db.AdminBootstraps.AnyAsync());
                return CurrentCode(key);
            });
            Assert.NotNull(competingAttempt);
            var concurrentFailure = await Assert.ThrowsAsync<InvalidOperationException>(() => competingAttempt);
            Assert.Equal("The initial administrator has already been created.", concurrentFailure.Message);

            await using (var check = factory.Services.CreateAsyncScope())
            {
                var db = check.ServiceProvider.GetRequiredService<ShopZaDbContext>();
                var users = check.ServiceProvider.GetRequiredService<UserManager<ShopZaUser>>();
                var user = await users.FindByEmailAsync(email);
                Assert.NotNull(user);
                userId = user.Id;
                Assert.True(user.EmailConfirmed);
                Assert.True(user.TwoFactorEnabled);
                Assert.Equal(["SuperAdministrator"], await users.GetRolesAsync(user));
                Assert.Equal(authenticatorKey, await users.GetAuthenticatorKeyAsync(user));
                var storedKey = await db.UserTokens.SingleAsync(token => token.UserId == user.Id &&
                    token.LoginProvider == "[AspNetUserStore]" && token.Name == "AuthenticatorKey");
                Assert.NotEqual(authenticatorKey, storedKey.Value);
                Assert.True(await users.VerifyTwoFactorTokenAsync(user, users.Options.Tokens.AuthenticatorTokenProvider,
                    CurrentCode(authenticatorKey!)));
                Assert.Equal(10, recoveryCodes.Length);
                Assert.Equal(26, recoveryCodes[0].Length);
                Assert.Equal(10, await db.AdminMfaRecoveryCodes.CountAsync(code => code.UserId == user.Id));
                Assert.DoesNotContain(await db.AdminMfaRecoveryCodes.Where(code => code.UserId == user.Id)
                    .Select(code => code.CodeHash).ToListAsync(), recoveryCodes.Contains);
                Assert.Equal(user.Id, (await db.AdminBootstraps.SingleAsync()).UserId);
                Assert.True(await db.AdminSecurityEvents.AnyAsync(audit => audit.ActorId == user.Id &&
                    audit.Event == "InitialAdministratorCreated"));
            }

            await Assert.ThrowsAsync<InvalidOperationException>(() =>
                CreateAsync(factory, request with { Email = $"second-{email}" }, secret,
                    _ => throw new InvalidOperationException("Authenticator callback should not run.")));
        }
        finally
        {
            if (userId.HasValue)
            {
                await using var cleanup = factory.Services.CreateAsyncScope();
                var db = cleanup.ServiceProvider.GetRequiredService<ShopZaDbContext>();
                await db.AdminSecurityEvents.Where(audit => audit.ActorId == userId.Value).ExecuteDeleteAsync();
                await db.AdminBootstraps.Where(marker => marker.UserId == userId.Value).ExecuteDeleteAsync();
                await db.Users.Where(user => user.Id == userId.Value).ExecuteDeleteAsync();
            }
        }
    }

    private static async Task<string[]> CreateAsync(WebApplicationFactory<Program> factory, AdminBootstrapRequest request,
        string secret, Func<string, Task<string>> code)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<IAdminBootstrapService>()
            .CreateAsync(request, secret, code, CancellationToken.None);
    }

    internal static string CurrentCode(string key, int stepOffset = 0)
    {
        const string alphabet = "ABCDEFGHIJKLMNOPQRSTUVWXYZ234567";
        var bytes = new List<byte>();
        var bits = 0;
        var value = 0;
        foreach (var character in key)
        {
            value = (value << 5) | alphabet.IndexOf(character);
            bits += 5;
            if (bits >= 8)
            {
                bits -= 8;
                bytes.Add((byte)(value >> bits));
            }
        }
        var counter = BitConverter.GetBytes(DateTimeOffset.UtcNow.ToUnixTimeSeconds() / 30 + stepOffset);
        if (BitConverter.IsLittleEndian) Array.Reverse(counter);
        var hash = HMACSHA1.HashData(bytes.ToArray(), counter);
        var offset = hash[^1] & 15;
        var number = ((hash[offset] & 127) << 24) | (hash[offset + 1] << 16) |
            (hash[offset + 2] << 8) | hash[offset + 3];
        return (number % 1_000_000).ToString("D6", System.Globalization.CultureInfo.InvariantCulture);
    }
}
