using System.Net;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using ShopZa.Infrastructure.Persistence;
using Xunit;

namespace ShopZa.IntegrationTests;

[Collection("PostgreSql")]
public sealed class ApiHealthTests
{
    [Fact]
    public async Task VersionEndpointReturnsApiVersion()
    {
        using var factory = new ShopZaApiFactory(string.Empty);
        using var client = factory.CreateClient();
        using var response = await client.GetAsync("/api/v1/version");
        response.EnsureSuccessStatusCode();

        using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.Equal("ShopZA", body.RootElement.GetProperty("name").GetString());
        Assert.Equal("1", body.RootElement.GetProperty("apiVersion").GetString());
    }

    [Fact]
    public async Task LivenessDoesNotDependOnDatabaseAvailability()
    {
        using var factory = new ShopZaApiFactory(string.Empty);
        using var client = factory.CreateClient();
        using var response = await client.GetAsync("/health/live");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Theory]
    [InlineData("")]
    [InlineData("Host=127.0.0.1;Port=1;Database=shopza;Username=shopza;Password=invalid;Timeout=1")]
    public async Task ReadinessFailsWhenDatabaseIsNotAvailable(string connectionString)
    {
        using var factory = new ShopZaApiFactory(connectionString);
        using var client = factory.CreateClient();
        using var response = await client.GetAsync("/health");

        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
    }

    [PostgreSqlFact]
    public async Task MigrationCreatesPlatformSchemaAndReadinessUsesPostgres()
    {
        var connectionString = Environment.GetEnvironmentVariable("SHOPZA_TEST_CONNECTION")
            ?? throw new InvalidOperationException("SHOPZA_TEST_CONNECTION is required for this test.");
        var options = new DbContextOptionsBuilder<ShopZaDbContext>()
            .UseNpgsql(connectionString)
            .Options;

        await using (var dbContext = new ShopZaDbContext(options))
        {
            await dbContext.Database.MigrateAsync();
            await using var command = dbContext.Database.GetDbConnection().CreateCommand();
            command.CommandText = "SELECT EXISTS (SELECT 1 FROM pg_namespace WHERE nspname = 'platform')";
            await dbContext.Database.OpenConnectionAsync();
            Assert.True((bool)(await command.ExecuteScalarAsync())!);
        }

        using var factory = new ShopZaApiFactory(connectionString);
        using var client = factory.CreateClient();
        using var response = await client.GetAsync("/health");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }
}

public sealed class ShopZaApiFactory : WebApplicationFactory<Program>
{
    private static readonly string VerificationKey = Convert.ToBase64String(
        System.Security.Cryptography.RandomNumberGenerator.GetBytes(32));
    private readonly string _connectionString;

    public ShopZaApiFactory() : this(string.Empty)
    {
    }

    public ShopZaApiFactory(string connectionString)
    {
        _connectionString = connectionString;
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Development");
        builder.ConfigureAppConfiguration((_, configuration) =>
        {
            configuration.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ConnectionStrings:ShopZa"] = _connectionString,
                ["Database:ApplyMigrationsOnStartup"] = "false",
                ["Uploads:RetryEnabled"] = "false",
                ["EmailVerification:HashKey"] = VerificationKey
            });
        });
    }
}

public sealed class PostgreSqlFactAttribute : FactAttribute
{
    public PostgreSqlFactAttribute()
    {
        if (string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("SHOPZA_TEST_CONNECTION")))
        {
            Skip = "Set SHOPZA_TEST_CONNECTION to run PostgreSQL integration tests.";
        }

    }
}

public sealed class PostgreSqlTheoryAttribute : TheoryAttribute
{
    public PostgreSqlTheoryAttribute()
    {
        if (string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("SHOPZA_TEST_CONNECTION")))
            Skip = "Set SHOPZA_TEST_CONNECTION to run PostgreSQL integration tests.";
    }
}
