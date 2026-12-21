using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using ShopZa.Infrastructure.Persistence;

namespace ShopZa.IntegrationTests;

[CollectionDefinition("PostgreSql", DisableParallelization = true)]
public sealed class PostgreSqlCollection : ICollectionFixture<PostgreSqlDatabaseFixture>
{
}

public sealed class PostgreSqlDatabaseFixture : IAsyncLifetime
{
    public async Task InitializeAsync()
    {
        var connectionString = Environment.GetEnvironmentVariable("SHOPZA_TEST_CONNECTION");
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            return;
        }

        using var factory = new ShopZaApiFactory(connectionString);
        await using var scope = factory.Services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<ShopZaDbContext>().Database.MigrateAsync();
    }

    public Task DisposeAsync() => Task.CompletedTask;
}
