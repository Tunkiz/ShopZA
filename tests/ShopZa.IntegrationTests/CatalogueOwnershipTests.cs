using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using ShopZa.Application.Catalogue;
using ShopZa.Application.Vendors;
using ShopZa.Contracts.Catalogue;
using ShopZa.Contracts.Vendors;
using ShopZa.Infrastructure.Identity;
using ShopZa.Infrastructure.Persistence;

namespace ShopZa.IntegrationTests;

[Collection("PostgreSql")]
public sealed class CatalogueOwnershipTests
{
    [PostgreSqlFact]
    public async Task VendorCannotReadOrMutateAnotherVendorsCatalogueObjects()
    {
        using var factory = new ShopZaApiFactory(Environment.GetEnvironmentVariable("SHOPZA_TEST_CONNECTION")!);
        await using (var migrationScope = factory.Services.CreateAsyncScope())
            await migrationScope.ServiceProvider.GetRequiredService<ShopZaDbContext>().Database.MigrateAsync();

        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<ShopZaDbContext>();
        await using var transaction = await db.Database.BeginTransactionAsync();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<ShopZaUser>>();
        var owner = NewUser("catalogue-owner");
        var otherOwner = NewUser("catalogue-other-owner");
        Assert.True((await users.CreateAsync(owner, "ValidPass1!")).Succeeded);
        Assert.True((await users.CreateAsync(otherOwner, "ValidPass1!")).Succeeded);

        var now = DateTimeOffset.UtcNow;
        var ownerVendorId = Guid.NewGuid();
        var otherVendorId = Guid.NewGuid();
        var categoryId = Guid.NewGuid();
        var storeId = Guid.NewGuid();
        db.Vendors.AddRange(
            NewVendor(ownerVendorId, owner.Email!, "Owner Vendor", now),
            NewVendor(otherVendorId, otherOwner.Email!, "Other Vendor", now));
        db.Categories.Add(new Category
        {
            Id = categoryId,
            Name = "Ownership Test",
            Slug = $"ownership-test-{categoryId:N}",
            IsActive = true,
            DisplayOrder = 0
        });
        db.Stores.Add(new Store
        {
            Id = storeId,
            VendorId = ownerVendorId,
            Name = "Owner Store",
            Slug = $"owner-store-{storeId:N}",
            Address = "1 Test Road",
            City = "Johannesburg",
            Province = "Gauteng",
            PhoneNumber = "+27115550100",
            MainCategory = "Food",
            CollectionEnabled = true,
            OperatingHours = "{}",
            Status = "Approved",
            CreatedAt = now,
            UpdatedAt = now
        });
        db.VendorUsers.AddRange(
            new VendorUser
            {
                Id = Guid.NewGuid(),
                VendorId = ownerVendorId,
                UserId = owner.Id,
                Role = "Owner",
                Status = "Active"
            },
            new VendorUser
            {
                Id = Guid.NewGuid(),
                VendorId = otherVendorId,
                UserId = otherOwner.Id,
                Role = "Owner",
                Status = "Active"
            });
        await db.SaveChangesAsync();

        var documentId = Guid.NewGuid();
        db.VendorDocuments.Add(new VendorDocument
        {
            Id = documentId,
            VendorId = ownerVendorId,
            DocumentType = "BusinessRegistration",
            StorageReference = "unreachable",
            FileName = "registration.pdf",
            ContentType = "application/pdf",
            SizeBytes = 10,
            VerificationStatus = "Pending",
            SubmittedAt = now
        });
        await db.SaveChangesAsync();

        var onboarding = scope.ServiceProvider.GetRequiredService<IVendorOnboardingService>();
        var otherApplication = await onboarding.GetMyApplicationAsync(otherOwner.Id, CancellationToken.None);
        Assert.NotNull(otherApplication);
        Assert.Equal("Other Vendor", otherApplication.BusinessName);
        Assert.Empty(otherApplication.Documents);
        Assert.Null(await onboarding.OpenDocumentAsync(otherOwner.Id, null, documentId, CancellationToken.None));
        var foreignStoreRequest = new VendorStoreRequest(
            "Foreign Store", "2 Test Road", "Johannesburg", "Gauteng", null, "+27115550101",
            "Food", true, new Dictionary<string, StoreOpeningHours>(),
            [new StoreServiceAreaRequest("City", "Johannesburg")]);
        Assert.Null(await onboarding.UpdateStoreAsync(
            otherOwner.Id, storeId, foreignStoreRequest, CancellationToken.None));

        var catalogue = scope.ServiceProvider.GetRequiredService<ICatalogueService>();
        var request = new ProductSaveRequest(
            storeId, categoryId, "Ownership Test Product",
            "A product used to verify vendor-level object access.",
            $"OWN-{Guid.NewGuid():N}", null, null, 19.99m, null, "Standard",
            CollectionOnly: true);
        var product = await catalogue.CreateProductAsync(owner.Id, request, CancellationToken.None);
        Assert.NotNull(product);
        var inventoryId = await db.InventoryItems
            .Where(item => item.ProductId == product.Id)
            .Select(item => item.Id)
            .SingleAsync();

        Assert.Empty(await catalogue.ListVendorProductsAsync(otherOwner.Id, null, CancellationToken.None));
        Assert.Null(await catalogue.GetVendorProductAsync(otherOwner.Id, product.Id, CancellationToken.None));
        Assert.Null(await catalogue.CreateProductAsync(otherOwner.Id, request, CancellationToken.None));
        Assert.Null(await catalogue.UpdateProductAsync(otherOwner.Id, product.Id, request, CancellationToken.None));
        Assert.Equal(CatalogueResult.NotFound,
            await catalogue.SubmitProductAsync(otherOwner.Id, product.Id, CancellationToken.None));
        Assert.Equal(CatalogueResult.NotFound,
            await catalogue.ArchiveProductAsync(otherOwner.Id, product.Id, CancellationToken.None));
        Assert.Null(await catalogue.OpenVendorImageAsync(
            otherOwner.Id, product.Id, Guid.NewGuid(), CancellationToken.None));
        await using (var image = new MemoryStream(new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A }))
        {
            Assert.Null(await catalogue.UploadProductImageAsync(
                otherOwner.Id, product.Id, "image.png", "image/png", image.Length, image, CancellationToken.None));
        }
        Assert.Empty(await catalogue.ListInventoryAsync(otherOwner.Id, CancellationToken.None));
        Assert.Equal(CatalogueResult.NotFound, await catalogue.UpdateInventoryAsync(
            otherOwner.Id, inventoryId, new InventoryUpdateRequest(1, 19.99m, "Count verified"),
            CancellationToken.None));

        await transaction.RollbackAsync();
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

    private static Vendor NewVendor(Guid id, string email, string name, DateTimeOffset now) => new()
    {
        Id = id,
        BusinessName = name,
        TradingName = name,
        RegistrationNumber = $"CAT-{id:N}",
        BusinessType = "Company",
        ContactPerson = "Test Owner",
        Email = email,
        PhoneNumber = "+27115550100",
        City = "Johannesburg",
        Province = "Gauteng",
        Status = "Approved",
        VerificationStatus = "Verified",
        AgreementVersion = "v1",
        CreatedAt = now,
        UpdatedAt = now
    };
}
