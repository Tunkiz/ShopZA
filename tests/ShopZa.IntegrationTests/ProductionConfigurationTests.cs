using Microsoft.Extensions.Configuration;
using ShopZa.Api;

namespace ShopZa.IntegrationTests;

public sealed class ProductionConfigurationTests
{
    [Fact]
    public void AcceptsConfiguredProductionDatabaseAndExplicitHosts()
    {
        var configuration = Configuration(
            "Host=db.example.test;Database=shopza;Username=shopza;Password=production-secret",
            "shopza.example.test;api.shopza.example.test");

        ProductionConfigurationValidator.Validate(configuration);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("Host=localhost;Password=shopza_dev")]
    public void RejectsMissingOrDevelopmentDatabaseCredentials(string? connectionString)
    {
        var configuration = Configuration(connectionString, "shopza.example.test");

        Assert.Throws<InvalidOperationException>(() => ProductionConfigurationValidator.Validate(configuration));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("*")]
    [InlineData("*.example.test")]
    public void RejectsMissingOrWildcardAllowedHosts(string? allowedHosts)
    {
        var configuration = Configuration(
            "Host=db.example.test;Database=shopza;Username=shopza;Password=production-secret",
            allowedHosts);

        Assert.Throws<InvalidOperationException>(() => ProductionConfigurationValidator.Validate(configuration));
    }

    private static IConfiguration Configuration(string? connectionString, string? allowedHosts) =>
        new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["ConnectionStrings:ShopZa"] = connectionString,
            ["AllowedHosts"] = allowedHosts
        }).Build();
}
