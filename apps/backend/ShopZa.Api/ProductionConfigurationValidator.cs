namespace ShopZa.Api;

public static class ProductionConfigurationValidator
{
    public static void Validate(IConfiguration configuration)
    {
        var connectionString = configuration.GetConnectionString("ShopZa");
        if (string.IsNullOrWhiteSpace(connectionString) ||
            connectionString.Contains("shopza_dev", StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException(
                "ConnectionStrings:ShopZa must use a production database credential outside development.");

        var allowedHosts = configuration["AllowedHosts"]?
            .Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries) ?? [];
        if (allowedHosts.Length == 0 || allowedHosts.Any(host => host.Contains('*')))
            throw new InvalidOperationException(
                "AllowedHosts must list explicit host names outside development.");
    }
}
