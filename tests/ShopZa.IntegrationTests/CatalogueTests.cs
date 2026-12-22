using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using ShopZa.Application.Catalogue;
using ShopZa.Contracts.Catalogue;
using ShopZa.Contracts.Discovery;
using ShopZa.Infrastructure.Identity;
using ShopZa.Infrastructure.Persistence;

namespace ShopZa.IntegrationTests;

[Collection("PostgreSql")]
public sealed class CatalogueTests
{
    [PostgreSqlFact]
    public async Task ProductLifecyclePublishesApprovedListingAndKeepsPriceAndStockImmediate()
    {
        var storagePath = Path.Combine(Path.GetTempPath(), $"shopza-product-images-{Guid.NewGuid():N}");
        using var root = new ShopZaApiFactory(Environment.GetEnvironmentVariable("SHOPZA_TEST_CONNECTION")!);
        using var factory = root.WithWebHostBuilder(builder => builder.ConfigureAppConfiguration((_, configuration) =>
            configuration.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ProductImages:StoragePath"] = storagePath
            })));
        await using (var scope = factory.Services.CreateAsyncScope())
            await scope.ServiceProvider.GetRequiredService<ShopZaDbContext>().Database.MigrateAsync();

        var categoryId = Guid.NewGuid();
        var vendorId = Guid.NewGuid();
        var storeId = Guid.NewGuid();
        var secondStoreId = Guid.NewGuid();
        var vendorUserId = Guid.NewGuid();
        var adminUserId = Guid.NewGuid();
        var productId = Guid.NewGuid();
        var secondProductId = Guid.NewGuid();
        var groupId = Guid.NewGuid();
        try
        {
            await using (var scope = factory.Services.CreateAsyncScope())
            {
                var users = scope.ServiceProvider.GetRequiredService<UserManager<ShopZaUser>>();
                var vendorUser = NewUser("catalogue-vendor");
                var adminUser = NewUser("catalogue-admin");
                Assert.True((await users.CreateAsync(vendorUser, "ValidPass1!")).Succeeded);
                Assert.True((await users.CreateAsync(adminUser, "ValidPass1!")).Succeeded);
                vendorUserId = vendorUser.Id;
                adminUserId = adminUser.Id;

                var db = scope.ServiceProvider.GetRequiredService<ShopZaDbContext>();
                db.Categories.Add(new Category
                {
                    Id = categoryId, Name = "Pantry", Slug = $"pantry-{categoryId:N}",
                    IsActive = true, DisplayOrder = 0
                });
                db.Vendors.Add(new Vendor
                {
                    Id = vendorId, BusinessName = "Catalogue Test Foods", TradingName = "Test Foods",
                    RegistrationNumber = "CAT-2026-001", BusinessType = "Company",
                    ContactPerson = "Test Owner", Email = vendorUser.Email!,
                    PhoneNumber = "+27115550100", City = "Johannesburg", Province = "Gauteng",
                    Status = "Approved", VerificationStatus = "Verified", AgreementVersion = "v1",
                    CreatedAt = DateTimeOffset.UtcNow, UpdatedAt = DateTimeOffset.UtcNow
                });
                db.Stores.AddRange(new Store
                {
                    Id = storeId, VendorId = vendorId, Name = "Test Foods Store",
                    Slug = $"test-foods-{storeId:N}", Address = "1 Example Road",
                    City = "Johannesburg", Province = "Gauteng", PhoneNumber = "+27115550100",
                    MainCategory = "Food", CollectionEnabled = true, OperatingHours = "{}",
                    Status = "Approved", CreatedAt = DateTimeOffset.UtcNow, UpdatedAt = DateTimeOffset.UtcNow
                }, new Store
                {
                    Id = secondStoreId, VendorId = vendorId, Name = "Another Test Store",
                    Slug = $"another-test-foods-{secondStoreId:N}", Address = "2 Example Road",
                    City = "Johannesburg", Province = "Gauteng", PhoneNumber = "+27115550101",
                    MainCategory = "Food", CollectionEnabled = true, OperatingHours = "{}",
                    Status = "Approved", CreatedAt = DateTimeOffset.UtcNow, UpdatedAt = DateTimeOffset.UtcNow
                });
                db.StoreServiceAreas.Add(new StoreServiceArea
                {
                    Id = Guid.NewGuid(), StoreId = storeId, AreaType = "Province",
                    AreaValue = "Gauteng", IsActive = true
                });
                db.StoreServiceAreas.Add(new StoreServiceArea
                {
                    Id = Guid.NewGuid(), StoreId = secondStoreId, AreaType = "Suburb",
                    AreaValue = "Johannesburg", IsActive = true
                });
                db.VendorUsers.Add(new VendorUser
                {
                    Id = Guid.NewGuid(), VendorId = vendorId, UserId = vendorUserId,
                    Role = "Owner", Status = "Active"
                });
                await db.SaveChangesAsync();
            }

            var request = new ProductSaveRequest(storeId, categoryId, "Long Life Milk",
                "Shelf-stable whole milk in a sealed one-litre carton.", "MILK-1L",
                "06012345678901", "Test Dairy", 19.99m, null, "Standard");
            var requestWithParcel = request with
            {
                WeightKg = 0.5m,
                PackedLengthCm = 20m,
                PackedWidthCm = 10m,
                PackedHeightCm = 8m
            };
            Guid imageId;
            await using (var scope = factory.Services.CreateAsyncScope())
            {
                var service = scope.ServiceProvider.GetRequiredService<ICatalogueService>();
                Assert.Null(await service.CreateProductAsync(vendorUserId,
                    request with { Sku = "INVALID-PARCEL", WeightKg = 30.001m }, CancellationToken.None));
                Assert.Null(await service.CreateProductAsync(vendorUserId,
                    request with { Sku = "INVALID-PRECISION", WeightKg = 0.1234m }, CancellationToken.None));
                var group = await service.CreateProductGroupAsync(
                    new ProductGroupRequest("Long Life Milk 1L", request.Gtin, categoryId), CancellationToken.None);
                Assert.NotNull(group);
                groupId = group.Id;

                var product = await service.CreateProductAsync(vendorUserId, request, CancellationToken.None);
                Assert.NotNull(product);
                productId = product.Id;
                Assert.Equal("Draft", product.Status);
                Assert.Null(product.ProductGroupId);
                Assert.Equal(groupId, product.SuggestedProductGroupId);

                var db = scope.ServiceProvider.GetRequiredService<ShopZaDbContext>();
                var mismatchedInventory = new InventoryItem
                {
                    Id = Guid.NewGuid(), ProductId = productId, StoreId = secondStoreId,
                    PhysicalQuantity = 0, ReservedQuantity = 0, UpdatedAt = DateTimeOffset.UtcNow
                };
                db.InventoryItems.Add(mismatchedInventory);
                await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
                db.Entry(mismatchedInventory).State = EntityState.Detached;

                var pngSignature = new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A };
                await using (var invalidImage = new MemoryStream(new byte[] { 1, 2, 3 }))
                    await Assert.ThrowsAsync<InvalidDataException>(() => service.UploadProductImageAsync(
                        vendorUserId, productId, "not-an-image.png", "image/png", 3,
                        invalidImage, CancellationToken.None));
                await using var imageStream = new MemoryStream(pngSignature);
                var image = await service.UploadProductImageAsync(vendorUserId, productId,
                    "milk.png", "image/png", pngSignature.Length, imageStream, CancellationToken.None);
                Assert.NotNull(image);
                imageId = image.Id;
                Assert.Equal(CatalogueResult.ParcelDetailsIncomplete,
                    await service.SubmitProductAsync(vendorUserId, productId, CancellationToken.None));
                var parcelSaved = await service.UpdateProductAsync(
                    vendorUserId, productId, requestWithParcel, CancellationToken.None);
                Assert.NotNull(parcelSaved);
                Assert.True(parcelSaved.HasParcelDetails);
                Assert.Equal(0.5m, parcelSaved.WeightKg);
                Assert.Equal(CatalogueResult.Success,
                    await service.SubmitProductAsync(vendorUserId, productId, CancellationToken.None));
                Assert.Null(await service.GetPublicProductAsync(productId, CancellationToken.None));

                using var client = factory.CreateClient();
                using var hidden = await client.GetAsync($"/api/v1/products/{productId}");
                Assert.True(hidden.StatusCode == HttpStatusCode.NotFound,
                    $"Expected a hidden draft product to return 404, received {hidden.StatusCode}: " +
                    await hidden.Content.ReadAsStringAsync());

                Assert.Equal(CatalogueResult.Success,
                    await service.ReviewProductAsync(adminUserId, productId, true, null, CancellationToken.None));
                Assert.Equal(CatalogueResult.Success,
                    await service.AssignProductGroupAsync(productId, groupId, CancellationToken.None));

                var secondRequest = requestWithParcel with
                {
                    StoreId = secondStoreId, Sku = "MILK-1L-SECOND", CollectionOnly = true,
                    WeightKg = null, PackedLengthCm = null, PackedWidthCm = null, PackedHeightCm = null
                };
                var secondProduct = await service.CreateProductAsync(vendorUserId, secondRequest, CancellationToken.None);
                Assert.NotNull(secondProduct);
                Assert.True(secondProduct.CollectionOnly);
                Assert.False(secondProduct.HasParcelDetails);
                secondProductId = secondProduct.Id;
                await using (var secondImage = new MemoryStream(pngSignature))
                    Assert.NotNull(await service.UploadProductImageAsync(vendorUserId, secondProductId,
                        "milk-second.png", "image/png", pngSignature.Length, secondImage, CancellationToken.None));
                Assert.Equal(CatalogueResult.Success,
                    await service.SubmitProductAsync(vendorUserId, secondProductId, CancellationToken.None));
                Assert.Equal(CatalogueResult.Success,
                    await service.ReviewProductAsync(adminUserId, secondProductId, true, null, CancellationToken.None));
                Assert.Equal(CatalogueResult.Success,
                    await service.AssignProductGroupAsync(secondProductId, groupId, CancellationToken.None));

                using var descriptionSearch = await client.GetAsync(
                    "/api/v1/discovery/products?search=sealed%20whole%20milk&pageSize=10");
                Assert.Equal(HttpStatusCode.OK, descriptionSearch.StatusCode);
                var descriptionResults = await descriptionSearch.Content.ReadFromJsonAsync<DiscoveryProductPage>();
                Assert.NotNull(descriptionResults);
                Assert.Contains(descriptionResults.Items, result => result.Id == productId);
                Assert.Contains(descriptionResults.Items, result => result.OfferCount == 2);

                using var storeSearch = await client.GetAsync(
                    "/api/v1/discovery/products?search=Test%20Foods%20Store");
                Assert.Equal(HttpStatusCode.OK, storeSearch.StatusCode);
                var storeResults = await storeSearch.Content.ReadFromJsonAsync<DiscoveryProductPage>();
                Assert.NotNull(storeResults);
                Assert.Contains(storeResults.Items, result => result.StoreName == "Test Foods Store");

                using var deliverySearch = await client.GetAsync(
                    "/api/v1/discovery/products?deliveryCity=Johannesburg&deliveryProvince=Gauteng&deliverableOnly=true");
                Assert.Equal(HttpStatusCode.OK, deliverySearch.StatusCode);
                var deliveryResults = await deliverySearch.Content.ReadFromJsonAsync<DiscoveryProductPage>();
                Assert.NotNull(deliveryResults);
                Assert.Contains(deliveryResults.Items, result =>
                    result.StoreId == storeId && result.DeliveryAvailability == "Available");
                Assert.DoesNotContain(deliveryResults.Items, result => result.StoreId == secondStoreId);

                using var locationSearch = await client.GetAsync(
                    "/api/v1/discovery/products?deliveryCity=Johannesburg&deliveryProvince=Gauteng");
                Assert.Equal(HttpStatusCode.OK, locationSearch.StatusCode);
                var locationResults = await locationSearch.Content.ReadFromJsonAsync<DiscoveryProductPage>();
                Assert.NotNull(locationResults);
                Assert.Contains(locationResults.Items, result =>
                    result.StoreId == secondStoreId && result.DeliveryAvailability == "Collection only");

                using var invalidDeliveryFilter = await client.GetAsync(
                    "/api/v1/discovery/products?deliverableOnly=true");
                Assert.Equal(HttpStatusCode.BadRequest, invalidDeliveryFilter.StatusCode);

                using var negativePriceFilter = await client.GetAsync(
                    "/api/v1/discovery/products?minPrice=-0.01");
                Assert.Equal(HttpStatusCode.BadRequest, negativePriceFilter.StatusCode);

                using var oversizedPriceFilter = await client.GetAsync(
                    "/api/v1/discovery/products?maxPrice=10000000000");
                Assert.Equal(HttpStatusCode.BadRequest, oversizedPriceFilter.StatusCode);

                using var directory = await client.GetAsync("/api/v1/discovery/stores?city=Johannesburg");
                Assert.Equal(HttpStatusCode.OK, directory.StatusCode);
                var directoryResults = await directory.Content.ReadFromJsonAsync<DiscoveryStorePage>();
                Assert.NotNull(directoryResults);
                Assert.Equal(2, directoryResults.TotalCount);
                using var storePage = await client.GetAsync($"/api/v1/discovery/stores/test-foods-{storeId:N}");
                Assert.Equal(HttpStatusCode.OK, storePage.StatusCode);
                using var home = await client.GetAsync("/api/v1/discovery/home");
                Assert.Equal(HttpStatusCode.OK, home.StatusCode);

                using var published = await client.GetAsync($"/api/v1/products/{productId}");
                Assert.Equal(HttpStatusCode.OK, published.StatusCode);
                var publishedProduct = await published.Content.ReadFromJsonAsync<PublicProductResponse>();
                Assert.NotNull(publishedProduct);
                Assert.Equal(groupId, publishedProduct.ProductGroupId);
                Assert.Equal(0, publishedProduct.AvailableQuantity);
                Assert.True(publishedProduct.HasParcelDetails);
                Assert.False(publishedProduct.CollectionOnly);

                using var browse = await client.GetAsync(
                    $"/api/v1/products?categoryId={categoryId}&search=milk");
                Assert.Equal(HttpStatusCode.OK, browse.StatusCode);
                var results = await browse.Content.ReadFromJsonAsync<PublicProductResponse[]>();
                Assert.NotNull(results);
                Assert.Contains(results, result => result.Id == productId);

                using var offersResponse = await client.GetAsync($"/api/v1/products/{productId}/offers");
                Assert.Equal(HttpStatusCode.OK, offersResponse.StatusCode);
                var offers = await offersResponse.Content.ReadFromJsonAsync<ProductOfferResponse[]>();
                Assert.NotNull(offers);
                var offer = Assert.Single(offers);
                Assert.Equal(secondProductId, offer.ProductId);
                Assert.Equal("Collection only", offer.DeliveryAvailability);

                using var publicImage = await client.GetAsync($"/api/v1/products/{productId}/images/{imageId}");
                Assert.Equal(HttpStatusCode.OK, publicImage.StatusCode);

                var storedImagePath = Path.Combine(storagePath, await db.ProductImages.Where(item => item.Id == imageId)
                    .Select(item => item.StorageReference).SingleAsync());
                var storedImageBytes = await File.ReadAllBytesAsync(storedImagePath);
                File.Delete(storedImagePath);
                using var missingFileImage = await client.GetAsync($"/api/v1/products/{productId}/images/{imageId}");
                Assert.Equal(HttpStatusCode.NotFound, missingFileImage.StatusCode);
                await File.WriteAllBytesAsync(storedImagePath, storedImageBytes);

                var inventoryId = await scope.ServiceProvider.GetRequiredService<ShopZaDbContext>()
                    .InventoryItems.Where(item => item.ProductId == productId)
                    .Select(item => item.Id).SingleAsync();
                Assert.Equal(CatalogueResult.InvalidReason, await service.UpdateInventoryAsync(vendorUserId,
                    inventoryId, new InventoryUpdateRequest(8, 25m, null), CancellationToken.None));
                Assert.Equal(CatalogueResult.Success, await service.UpdateInventoryAsync(vendorUserId,
                    inventoryId, new InventoryUpdateRequest(8, 25m, "Physical count verified"),
                    CancellationToken.None));
                Assert.Equal(1, await scope.ServiceProvider.GetRequiredService<ShopZaDbContext>()
                    .StockMovements.CountAsync(movement => movement.InventoryItemId == inventoryId));
                using var updatedInventoryProduct = await client.GetAsync($"/api/v1/products/{productId}");
                var inStock = await updatedInventoryProduct.Content.ReadFromJsonAsync<PublicProductResponse>();
                Assert.NotNull(inStock);
                Assert.Equal(25m, inStock.Price);
                Assert.Equal(8, inStock.AvailableQuantity);

                var priceOnlyUpdate = requestWithParcel with { Price = 22m };
                var immediatePriceUpdate = await service.UpdateProductAsync(
                    vendorUserId, productId, priceOnlyUpdate, CancellationToken.None);
                Assert.NotNull(immediatePriceUpdate);
                Assert.Equal("Approved", immediatePriceUpdate.Status);
                Assert.Equal(22m, immediatePriceUpdate.Price);
                var parcelOnlyUpdate = requestWithParcel with { WeightKg = 0.75m };
                var immediateParcelUpdate = await service.UpdateProductAsync(
                    vendorUserId, productId, parcelOnlyUpdate, CancellationToken.None);
                Assert.NotNull(immediateParcelUpdate);
                Assert.Equal("Approved", immediateParcelUpdate.Status);
                Assert.Equal(0.75m, immediateParcelUpdate.WeightKg);
                var productWithoutParcel = await db.Products.SingleAsync(item => item.Id == productId);
                productWithoutParcel.WeightKg = null;
                await db.SaveChangesAsync();
                Assert.Equal(1, await service.CountApprovedProductsMissingParcelDetailsAsync(CancellationToken.None));
                var noParcelResponse = await service.GetPublicProductAsync(productId, CancellationToken.None);
                Assert.NotNull(noParcelResponse);
                Assert.False(noParcelResponse.HasParcelDetails);
                var legacyListing = await client.GetAsync(
                    "/api/v1/discovery/products?deliveryCity=Johannesburg&deliveryProvince=Gauteng");
                var legacyProducts = await legacyListing.Content.ReadFromJsonAsync<DiscoveryProductPage>();
                Assert.NotNull(legacyProducts);
                Assert.Contains(legacyProducts.Items, item =>
                    item.Id == productId && item.DeliveryAvailability == "Parcel details needed");
                productWithoutParcel.Status = "Pending approval";
                await db.SaveChangesAsync();
                Assert.Equal(CatalogueResult.InvalidState, await service.ReviewProductAsync(
                    adminUserId, productId, true, null, CancellationToken.None));
                productWithoutParcel.Status = "Approved";
                productWithoutParcel.WeightKg = 0.75m;
                await db.SaveChangesAsync();

                var sensitiveUpdate = requestWithParcel with { Name = "Long Life Milk Revised", Price = 22m };
                var needsReview = await service.UpdateProductAsync(
                    vendorUserId, productId, sensitiveUpdate, CancellationToken.None);
                Assert.NotNull(needsReview);
                Assert.Equal("Pending approval", needsReview.Status);
                using var hiddenAfterChange = await client.GetAsync($"/api/v1/products/{productId}");
                Assert.Equal(HttpStatusCode.NotFound, hiddenAfterChange.StatusCode);
                using var hiddenImageAfterChange = await client.GetAsync(
                    $"/api/v1/products/{productId}/images/{imageId}");
                Assert.Equal(HttpStatusCode.NotFound, hiddenImageAfterChange.StatusCode);
            }
        }
        finally
        {
            await using var scope = factory.Services.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<ShopZaDbContext>();
            if (productId != Guid.Empty)
            {
                var productIds = new[] { productId, secondProductId }.Where(id => id != Guid.Empty).ToArray();
                var inventoryIds = await db.InventoryItems.Where(item => productIds.Contains(item.ProductId))
                    .Select(item => item.Id).ToArrayAsync();
                await db.StockMovements.Where(movement => inventoryIds.Contains(movement.InventoryItemId))
                    .ExecuteDeleteAsync();
                await db.Products.Where(product => productIds.Contains(product.Id)).ExecuteDeleteAsync();
            }
            if (groupId != Guid.Empty)
                await db.ProductGroups.Where(group => group.Id == groupId).ExecuteDeleteAsync();
            if (storeId != Guid.Empty)
                await db.Stores.Where(store => store.Id == storeId).ExecuteDeleteAsync();
            if (secondStoreId != Guid.Empty)
                await db.Stores.Where(store => store.Id == secondStoreId).ExecuteDeleteAsync();
            if (vendorId != Guid.Empty)
                await db.Vendors.Where(vendor => vendor.Id == vendorId).ExecuteDeleteAsync();
            if (categoryId != Guid.Empty)
                await db.Categories.Where(category => category.Id == categoryId).ExecuteDeleteAsync();
            if (vendorUserId != Guid.Empty)
            {
                var user = await scope.ServiceProvider.GetRequiredService<UserManager<ShopZaUser>>()
                    .FindByIdAsync(vendorUserId.ToString());
                if (user is not null)
                    Assert.True((await scope.ServiceProvider.GetRequiredService<UserManager<ShopZaUser>>()
                        .DeleteAsync(user)).Succeeded);
            }
            if (adminUserId != Guid.Empty)
            {
                var users = scope.ServiceProvider.GetRequiredService<UserManager<ShopZaUser>>();
                var user = await users.FindByIdAsync(adminUserId.ToString());
                if (user is not null) Assert.True((await users.DeleteAsync(user)).Succeeded);
            }
            if (Directory.Exists(storagePath)) Directory.Delete(storagePath, recursive: true);
        }
    }

    private static ShopZaUser NewUser(string prefix)
    {
        var email = $"{prefix}-{Guid.NewGuid():N}@example.test";
        return new ShopZaUser
        {
            UserName = email,
            Email = email,
            EmailConfirmed = true,
            Status = "Active",
            FirstName = "Catalogue",
            LastName = "Tester",
            CreatedAt = DateTimeOffset.UtcNow,
            UpdatedAt = DateTimeOffset.UtcNow
        };
    }
}
