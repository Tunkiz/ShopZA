using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using ShopZa.Application.Shopping;
using ShopZa.Infrastructure.Persistence;
using ShopZa.Infrastructure.Shopping;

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
        services.AddScoped<ICartService, CartService>();

        return services;
    }
}
