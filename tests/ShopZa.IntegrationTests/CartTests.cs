using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using ShopZa.Application.Shopping;
using ShopZa.Contracts.Shopping;
using ShopZa.Infrastructure.Persistence;

namespace ShopZa.IntegrationTests;

[Collection("PostgreSql")]
public sealed class CartTests
{
    [PostgreSqlFact]
    public async Task GuestCartReturnsGroupedPricesAndRejectsInsufficientStock()
    {
        using var factory = new ShopZaApiFactory(Environment.GetEnvironmentVariable("SHOPZA_TEST_CONNECTION")!);
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ShopZaDbContext>();
        await db.Database.MigrateAsync();

        var storeId = Guid.NewGuid();
        var productId = Guid.NewGuid();
        var secondStoreId = Guid.NewGuid();
        var secondProductId = Guid.NewGuid();
        Guid? cartId = null;
        db.Stores.Add(new Store { Id = storeId, Name = "Test Store", IsActive = true, CollectionAvailable = true });
        db.Stores.Add(new Store { Id = secondStoreId, Name = "Second Store", IsActive = true, CollectionAvailable = true });
        db.CatalogueProducts.Add(new CatalogueProduct
        {
            Id = productId,
            StoreId = storeId,
            Sku = "TEST-001",
            Name = "Test product",
            UnitPrice = 115m,
            VatRate = 0.15m,
            WeightKg = 1m,
            CollectionOnly = false,
            IsApproved = true,
            IsActive = true
        });
        db.InventoryItems.Add(new InventoryItem
        {
            Id = Guid.NewGuid(),
            ProductId = productId,
            StoreId = storeId,
            PhysicalQuantity = 2,
            ReservedQuantity = 0,
            UpdatedAt = DateTimeOffset.UtcNow
        });
        db.CatalogueProducts.Add(new CatalogueProduct
        {
            Id = secondProductId,
            StoreId = secondStoreId,
            Sku = "TEST-002",
            Name = "Second product",
            UnitPrice = 50m,
            VatRate = 0m,
            IsApproved = true,
            IsActive = true
        });
        db.InventoryItems.Add(new InventoryItem
        {
            Id = Guid.NewGuid(),
            ProductId = secondProductId,
            StoreId = secondStoreId,
            PhysicalQuantity = 2,
            UpdatedAt = DateTimeOffset.UtcNow
        });
        await db.SaveChangesAsync();

        try
        {
            using var client = factory.CreateClient(new WebApplicationFactoryClientOptions
            {
                BaseAddress = new Uri("https://localhost")
            });
            using var missingCsrf = await client.PostAsJsonAsync("/api/v1/carts/me/items",
                new { productId, quantity = 1 });
            Assert.Equal(HttpStatusCode.BadRequest, missingCsrf.StatusCode);
            await SetCsrfAsync(client);

            using var added = await client.PostAsJsonAsync("/api/v1/carts/me/items",
                new { productId, quantity = 1 });
            Assert.Equal(HttpStatusCode.OK, added.StatusCode);
            using var body = JsonDocument.Parse(await added.Content.ReadAsStringAsync());
            var token = body.RootElement.GetProperty("guestCartToken").GetString();
            Assert.False(string.IsNullOrWhiteSpace(token));
            cartId = body.RootElement.GetProperty("id").GetGuid();
            Assert.Equal(115m, body.RootElement.GetProperty("subtotal").GetDecimal());
            Assert.Equal(15m, body.RootElement.GetProperty("vatTotal").GetDecimal());
            Assert.Equal(1, body.RootElement.GetProperty("itemCount").GetInt32());

            client.DefaultRequestHeaders.Remove("X-ShopZa-Cart-Token");
            client.DefaultRequestHeaders.Add("X-ShopZa-Cart-Token", token);
            await SetCsrfAsync(client);
            using var tooMany = await client.PostAsJsonAsync("/api/v1/carts/me/items",
                new { productId, quantity = 2 });
            Assert.Equal(HttpStatusCode.Conflict, tooMany.StatusCode);

            using var secondAdded = await client.PostAsJsonAsync("/api/v1/carts/me/items",
                new { productId = secondProductId, quantity = 1 });
            Assert.Equal(HttpStatusCode.OK, secondAdded.StatusCode);
            using var secondBody = JsonDocument.Parse(await secondAdded.Content.ReadAsStringAsync());
            Assert.Equal(2, secondBody.RootElement.GetProperty("stores").GetArrayLength());
            Assert.Equal(165m, secondBody.RootElement.GetProperty("subtotal").GetDecimal());

            using var get = await client.GetAsync("/api/v1/carts/me");
            Assert.Equal(HttpStatusCode.OK, get.StatusCode);
            using var cart = JsonDocument.Parse(await get.Content.ReadAsStringAsync());
            Assert.Equal(cartId, cart.RootElement.GetProperty("id").GetGuid());
            Assert.Equal(2, cart.RootElement.GetProperty("stores").GetArrayLength());
            Assert.Equal(165m, cart.RootElement.GetProperty("subtotal").GetDecimal());

            var secondLine = cart.RootElement.GetProperty("stores").EnumerateArray()
                .Single(store => store.GetProperty("storeId").GetGuid() == secondStoreId)
                .GetProperty("items")[0].GetProperty("id").GetGuid();
            using var updated = await client.PutAsJsonAsync($"/api/v1/carts/me/items/{secondLine}", new { quantity = 2 });
            Assert.Equal(HttpStatusCode.OK, updated.StatusCode);
            using var updatedCart = JsonDocument.Parse(await updated.Content.ReadAsStringAsync());
            Assert.Equal(215m, updatedCart.RootElement.GetProperty("subtotal").GetDecimal());
            using var removed = await client.DeleteAsync($"/api/v1/carts/me/items/{secondLine}");
            Assert.Equal(HttpStatusCode.OK, removed.StatusCode);
            using var removedCart = JsonDocument.Parse(await removed.Content.ReadAsStringAsync());
            Assert.Equal(115m, removedCart.RootElement.GetProperty("subtotal").GetDecimal());

            using var otherClient = factory.CreateClient(new WebApplicationFactoryClientOptions
            {
                BaseAddress = new Uri("https://localhost")
            });
            using var otherCartResponse = await otherClient.GetAsync("/api/v1/carts/me");
            using var otherCart = JsonDocument.Parse(await otherCartResponse.Content.ReadAsStringAsync());
            Assert.Equal(0, otherCart.RootElement.GetProperty("itemCount").GetInt32());
        }
        finally
        {
            if (cartId.HasValue)
                db.Carts.RemoveRange(db.Carts.Where(cart => cart.Id == cartId.Value));
            db.InventoryItems.RemoveRange(db.InventoryItems.Where(item => item.ProductId == productId || item.ProductId == secondProductId));
            db.CatalogueProducts.RemoveRange(db.CatalogueProducts.Where(item => item.Id == productId || item.Id == secondProductId));
            db.Stores.RemoveRange(db.Stores.Where(item => item.Id == storeId || item.Id == secondStoreId));
            await db.SaveChangesAsync();
        }
    }

    [PostgreSqlFact]
    public async Task GuestCartMergesNewProductIntoExistingCustomerCart()
    {
        using var factory = new ShopZaApiFactory(Environment.GetEnvironmentVariable("SHOPZA_TEST_CONNECTION")!);
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ShopZaDbContext>();
        await db.Database.MigrateAsync();
        var storeId = Guid.NewGuid();
        var customerId = Guid.NewGuid();
        var firstId = Guid.NewGuid();
        var secondId = Guid.NewGuid();
        db.Stores.Add(new Store { Id = storeId, Name = "Merge Store", IsActive = true });
        foreach (var id in new[] { firstId, secondId })
        {
            db.CatalogueProducts.Add(new CatalogueProduct
            {
                Id = id, StoreId = storeId, Sku = id.ToString(), Name = "Product",
                UnitPrice = 10m, IsApproved = true, IsActive = true
            });
            db.InventoryItems.Add(new InventoryItem
            {
                Id = Guid.NewGuid(), ProductId = id, StoreId = storeId,
                PhysicalQuantity = 2, UpdatedAt = DateTimeOffset.UtcNow
            });
        }
        await db.SaveChangesAsync();
        string? token = null;
        try
        {
            using (var customerScope = factory.Services.CreateScope())
            {
                var service = customerScope.ServiceProvider.GetRequiredService<ICartService>();
                var result = await service.AddAsync(customerId, null, new AddCartItemRequest(firstId, null, 1), CancellationToken.None);
                Assert.Null(result.Failure);
            }
            using (var guestScope = factory.Services.CreateScope())
            {
                var service = guestScope.ServiceProvider.GetRequiredService<ICartService>();
                var result = await service.AddAsync(null, null, new AddCartItemRequest(secondId, null, 1), CancellationToken.None);
                Assert.Null(result.Failure);
                token = Assert.IsType<string>(result.Cart!.GuestCartToken);
            }
            using (var mergeScope = factory.Services.CreateScope())
            {
                var service = mergeScope.ServiceProvider.GetRequiredService<ICartService>();
                var result = await service.MergeAsync(customerId, token, CancellationToken.None);
                Assert.Null(result.Failure);
                Assert.Equal(2, result.Cart!.ItemCount);
                Assert.Equal(20m, result.Cart.Subtotal);
                Assert.Equal(2, Assert.Single(result.Cart.Stores).Items.Count);
            }
            using (var verificationScope = factory.Services.CreateScope())
            {
                var service = verificationScope.ServiceProvider.GetRequiredService<ICartService>();
                var customerCart = await service.GetAsync(customerId, null, CancellationToken.None);
                Assert.Equal(2, customerCart.Cart!.ItemCount);
                var guestCart = await service.GetAsync(null, token, CancellationToken.None);
                Assert.Equal(0, guestCart.Cart!.ItemCount);
            }
        }
        finally
        {
            var affectedCarts = await db.Carts
                .Where(cart => cart.CustomerId == customerId || cart.Items.Any(item => item.StoreId == storeId))
                .ToListAsync();
            db.Carts.RemoveRange(affectedCarts);
            db.InventoryItems.RemoveRange(db.InventoryItems.Where(item => item.StoreId == storeId));
            db.CatalogueProducts.RemoveRange(db.CatalogueProducts.Where(item => item.StoreId == storeId));
            db.Stores.RemoveRange(db.Stores.Where(item => item.Id == storeId));
            await db.SaveChangesAsync();
        }
    }

    private static async Task SetCsrfAsync(HttpClient client)
    {
        using var response = await client.GetAsync("/api/v1/auth/antiforgery");
        response.EnsureSuccessStatusCode();
        using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        client.DefaultRequestHeaders.Remove("X-CSRF-TOKEN");
        client.DefaultRequestHeaders.Add("X-CSRF-TOKEN", body.RootElement.GetProperty("token").GetString());
    }
}
