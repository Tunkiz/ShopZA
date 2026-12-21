using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using ShopZa.Infrastructure.Persistence;

namespace ShopZa.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddShopZaInfrastructure(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        var connectionString = configuration.GetConnectionString("ShopZa")
            ?? throw new InvalidOperationException("Connection string 'ShopZa' is required.");

        services.AddDbContext<ShopZaDbContext>(options =>
            options.UseNpgsql(connectionString));

        return services;
    }
}
