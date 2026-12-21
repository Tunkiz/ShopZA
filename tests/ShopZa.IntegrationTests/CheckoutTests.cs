using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using ShopZa.Contracts.Shopping;
using ShopZa.Infrastructure.Persistence;

namespace ShopZa.IntegrationTests;

[Collection("PostgreSql")]
public sealed class CheckoutTests
{
    [PostgreSqlFact]
    public async Task GuestCanQuoteCollectionAndReadAnExpiringDeliveryQuote()
    {
        using var factory = new ShopZaApiFactory(Environment.GetEnvironmentVariable("SHOPZA_TEST_CONNECTION")!);
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ShopZaDbContext>();
        await db.Database.MigrateAsync();

        var vendorId = Guid.NewGuid();
        var categoryId = Guid.NewGuid();
        var storeId = Guid.NewGuid();
        var productId = Guid.NewGuid();
        Guid cartId = Guid.Empty;

        db.Vendors.Add(new Vendor
        {
            Id = vendorId, BusinessName = "Checkout Test", TradingName = "Checkout Test",
            RegistrationNumber = $"CHK-{vendorId:N}", BusinessType = "Company",
            ContactPerson = "Test Owner", Email = $"{vendorId:N}@example.test",
            PhoneNumber = "+27115550100", City = "Johannesburg", Province = "Gauteng",
            Status = "Approved", VerificationStatus = "Verified", AgreementVersion = "1",
            CreatedAt = DateTimeOffset.UtcNow, UpdatedAt = DateTimeOffset.UtcNow
        });
        db.Categories.Add(new Category
        {
            Id = categoryId, Name = "Checkout test", Slug = $"checkout-{categoryId:N}", IsActive = true
        });
        db.Stores.Add(new Store
        {
            Id = storeId, VendorId = vendorId, Name = "Checkout Store", Slug = $"checkout-{storeId:N}",
            Address = "1 Test Road", City = "Johannesburg", Province = "Gauteng",
            PhoneNumber = "+27115550100", MainCategory = "General", CollectionEnabled = true,
            Status = "Approved", CreatedAt = DateTimeOffset.UtcNow, UpdatedAt = DateTimeOffset.UtcNow
        });
        db.Products.Add(new Product
        {
            Id = productId, StoreId = storeId, CategoryId = categoryId, Name = "Checkout product",
            Slug = $"checkout-product-{productId:N}", Description = "A product for checkout testing.",
            Sku = $"CHECKOUT-{productId:N}", Price = 115m, VatCategory = "Standard",
            Status = "Approved", WeightKg = 0.5m, PackedLengthCm = 20m,
            PackedWidthCm = 10m, PackedHeightCm = 8m,
            CreatedAt = DateTimeOffset.UtcNow, UpdatedAt = DateTimeOffset.UtcNow
        });
        db.InventoryItems.Add(new InventoryItem
        {
            Id = Guid.NewGuid(), ProductId = productId, StoreId = storeId,
            PhysicalQuantity = 4, ReservedQuantity = 0, UpdatedAt = DateTimeOffset.UtcNow
        });
        await db.SaveChangesAsync();

        try
        {
            using var customerScope = factory.Services.CreateScope();
            var cartService = customerScope.ServiceProvider.GetRequiredService<ShopZa.Application.Shopping.ICartService>();
            var cartResult = await cartService.AddAsync(
                null, null, new AddCartItemRequest(productId, null, 2), CancellationToken.None);
            Assert.Null(cartResult.Failure);
            cartId = cartResult.Cart!.Id;
            var guestToken = Assert.IsType<string>(cartResult.Cart.GuestCartToken);

            using var client = factory.CreateClient(new WebApplicationFactoryClientOptions
            {
                BaseAddress = new Uri("https://localhost")
            });
            client.DefaultRequestHeaders.Add("X-ShopZa-Cart-Token", guestToken);
            await SetCsrfAsync(client);

            using var invalidLocation = await client.PostAsJsonAsync("/api/v1/checkout/quote",
                new CheckoutQuoteRequest("Delivery"));
            Assert.Equal(HttpStatusCode.BadRequest, invalidLocation.StatusCode);

            using var deliveryResponse = await client.PostAsJsonAsync("/api/v1/checkout/quote",
                new CheckoutQuoteRequest("Delivery", "Johannesburg", "Gauteng"));
            Assert.Equal(HttpStatusCode.OK, deliveryResponse.StatusCode);
            var deliveryQuote = await deliveryResponse.Content.ReadFromJsonAsync<CheckoutQuoteResponse>();
            Assert.NotNull(deliveryQuote);
            Assert.Equal(230m, deliveryQuote.ItemSubtotal);
            Assert.Null(deliveryQuote.DeliveryTotal);
            Assert.Null(deliveryQuote.GrandTotal);
            var deliveryStore = Assert.Single(deliveryQuote.Stores);
            Assert.False(deliveryStore.Available);
            Assert.Equal("A delivery price is not available yet.", deliveryStore.UnavailableReason);
            Assert.Equal(230m, deliveryStore.ItemSubtotal);

            using var readResponse = await client.GetAsync($"/api/v1/checkout/{deliveryQuote.Id}");
            Assert.Equal(HttpStatusCode.OK, readResponse.StatusCode);
            var readQuote = await readResponse.Content.ReadFromJsonAsync<CheckoutQuoteResponse>();
            Assert.Equal(deliveryQuote.Id, readQuote!.Id);

            client.DefaultRequestHeaders.Remove("X-ShopZa-Cart-Token");
            client.DefaultRequestHeaders.Add("X-ShopZa-Cart-Token", "another-guest-token");
            using var forbiddenQuote = await client.GetAsync($"/api/v1/checkout/{deliveryQuote.Id}");
            Assert.Equal(HttpStatusCode.NotFound, forbiddenQuote.StatusCode);
            client.DefaultRequestHeaders.Remove("X-ShopZa-Cart-Token");
            client.DefaultRequestHeaders.Add("X-ShopZa-Cart-Token", guestToken);

            using var collectionResponse = await client.PostAsJsonAsync("/api/v1/checkout/quote",
                new CheckoutQuoteRequest("Collection"));
            Assert.Equal(HttpStatusCode.OK, collectionResponse.StatusCode);
            var collectionQuote = await collectionResponse.Content.ReadFromJsonAsync<CheckoutQuoteResponse>();
            Assert.NotNull(collectionQuote);
            Assert.Equal(0m, collectionQuote.DeliveryTotal);
            Assert.Equal(230m, collectionQuote.GrandTotal);
            Assert.True(Assert.Single(collectionQuote.Stores).Available);

            var storedDeliveryQuote = await db.DeliveryQuotes.SingleAsync(
                quote => quote.CheckoutSessionId == deliveryQuote.Id);
            Assert.Equal("stub", storedDeliveryQuote.ProviderCode);
            Assert.Equal("Unavailable", storedDeliveryQuote.Status);
            Assert.Null(storedDeliveryQuote.Amount);
            Assert.Equal("ZAR", storedDeliveryQuote.Currency);

            var deliverySession = await db.CheckoutSessions.SingleAsync(session => session.Id == deliveryQuote.Id);
            Assert.Equal("Quoted", deliverySession.Status);
            Assert.True(deliverySession.QuoteExpiresAt > DateTimeOffset.UtcNow);
            using (var snapshot = JsonDocument.Parse(deliverySession.CartSnapshot))
                Assert.Equal("Standard", snapshot.RootElement[0].GetProperty("vatCategory").GetString());
            using (var address = JsonDocument.Parse(deliverySession.DeliveryAddressSnapshot!))
                Assert.Equal("Johannesburg", address.RootElement.GetProperty("city").GetString());

            deliverySession.QuoteExpiresAt = DateTimeOffset.UtcNow.AddSeconds(-1);
            await db.SaveChangesAsync();
            using var expiredResponse = await client.GetAsync($"/api/v1/checkout/{deliveryQuote.Id}");
            Assert.Equal(HttpStatusCode.Gone, expiredResponse.StatusCode);
            Assert.Equal("Expired", await db.CheckoutSessions.AsNoTracking()
                .Where(session => session.Id == deliveryQuote.Id)
                .Select(session => session.Status)
                .SingleAsync());
        }
        finally
        {
            db.DeliveryQuotes.RemoveRange(db.DeliveryQuotes.Where(quote => quote.StoreId == storeId));
            db.CheckoutSessions.RemoveRange(db.CheckoutSessions.Where(session => session.CartId == cartId));
            if (cartId != Guid.Empty)
            {
                var cart = await db.Carts.SingleOrDefaultAsync(entry => entry.Id == cartId);
                if (cart is not null)
                    db.Carts.Remove(cart);
            }
            db.InventoryItems.RemoveRange(db.InventoryItems.Where(item => item.ProductId == productId));
            db.Products.RemoveRange(db.Products.Where(item => item.Id == productId));
            db.Stores.RemoveRange(db.Stores.Where(item => item.Id == storeId));
            db.Vendors.RemoveRange(db.Vendors.Where(item => item.Id == vendorId));
            db.Categories.RemoveRange(db.Categories.Where(item => item.Id == categoryId));
            await db.SaveChangesAsync();
        }
    }

    private static async Task SetCsrfAsync(HttpClient client)
    {
        using var response = await client.GetAsync("/api/v1/auth/antiforgery");
        response.EnsureSuccessStatusCode();
        using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        client.DefaultRequestHeaders.Add("X-CSRF-TOKEN", body.RootElement.GetProperty("token").GetString());
    }
}
