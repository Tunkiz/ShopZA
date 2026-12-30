using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using ShopZa.Infrastructure.Identity;
using ShopZa.Infrastructure.Persistence;
using ShopZa.Infrastructure.Uploads;

namespace ShopZa.IntegrationTests;

[Collection("PostgreSql")]
public sealed class PendingUploadQueueTests
{
    [PostgreSqlFact]
    public async Task QuotaIsAtomicAndCleanupExpiresOnlyOldQuarantineFiles()
    {
        var storagePath = Path.Combine(Path.GetTempPath(), $"shopza-quarantine-{Guid.NewGuid():N}");
        using var root = new ShopZaApiFactory(Environment.GetEnvironmentVariable("SHOPZA_TEST_CONNECTION")!);
        using var factory = root.WithWebHostBuilder(builder => builder.ConfigureAppConfiguration((_, configuration) =>
            configuration.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Uploads:QuarantinePath"] = storagePath,
                ["ProductImages:StoragePath"] = Path.Combine(storagePath, "images"),
                ["VendorDocuments:StoragePath"] = Path.Combine(storagePath, "documents")
            })));
        var user = new ShopZaUser { UserName = $"upload-{Guid.NewGuid():N}", Status = "Active" };
        var vendorId = Guid.NewGuid();
        var storeId = Guid.NewGuid();
        var categoryId = Guid.NewGuid();
        var productId = Guid.NewGuid();
        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ShopZaDbContext>();
            await db.Database.MigrateAsync();
            db.Users.Add(user);
            db.Vendors.Add(new Vendor
            {
                Id = vendorId, BusinessName = "Test", TradingName = "Test", RegistrationNumber = "TEST",
                BusinessType = "Company", ContactPerson = "Test", Email = "test@example.test",
                PhoneNumber = "123", City = "Test", Province = "Test", Status = "Draft",
                VerificationStatus = "Pending", AgreementVersion = "v1",
                CreatedAt = DateTimeOffset.UtcNow, UpdatedAt = DateTimeOffset.UtcNow
            });
            db.VendorUsers.Add(new VendorUser
                { Id = Guid.NewGuid(), VendorId = vendorId, UserId = user.Id, Role = "Owner", Status = "Active" });
            db.Categories.Add(new Category { Id = categoryId, Name = "Test", Slug = $"test-{categoryId:N}",
                IsActive = true, DisplayOrder = 0 });
            db.Stores.Add(new Store
            {
                Id = storeId, VendorId = vendorId, Name = "Test", Slug = $"test-{storeId:N}", Address = "Test",
                City = "Test", Province = "Test", PhoneNumber = "123", MainCategory = "Test",
                OperatingHours = "{}", Status = "Approved", CreatedAt = DateTimeOffset.UtcNow,
                UpdatedAt = DateTimeOffset.UtcNow
            });
            db.Products.Add(new Product
            {
                Id = productId, StoreId = storeId, CategoryId = categoryId, Name = "Test",
                Slug = $"test-{productId:N}", Description = "Test", Sku = "TEST",
                Price = 1, VatCategory = "Standard", Status = "Draft",
                CreatedAt = DateTimeOffset.UtcNow, UpdatedAt = DateTimeOffset.UtcNow
            });
            await db.SaveChangesAsync();
        }
        try
        {
            var attempts = await Task.WhenAll(Enumerable.Range(0, 25).Select(async index =>
            {
                await using var scope = factory.Services.CreateAsyncScope();
                await using var input = new MemoryStream("%PDF-test"u8.ToArray());
                try
                {
                    await scope.ServiceProvider.GetRequiredService<PendingUploadQueue>().EnqueueAsync(
                        user.Id, vendorId, PendingUploadQueue.Document, "test.pdf", "application/pdf",
                        $"Type{index}", null, input, CancellationToken.None);
                    return true;
                }
                catch (UploadQueueFullException)
                {
                    return false;
                }
            }));
            Assert.Equal(20, attempts.Count(value => value));

            await using var scope = factory.Services.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<ShopZaDbContext>();
            var oldest = await db.PendingUploads.Where(item => item.UserId == user.Id).FirstAsync();
            oldest.CreatedAt = DateTimeOffset.UtcNow.AddHours(-25);
            await db.SaveChangesAsync();
            var storage = scope.ServiceProvider.GetRequiredService<QuarantineStorage>();
            await using var orphanInput = new MemoryStream("orphan"u8.ToArray());
            var orphan = await storage.SaveAsync(orphanInput, CancellationToken.None);
            File.SetLastWriteTimeUtc(Path.Combine(storagePath, orphan), DateTime.UtcNow.AddHours(-25));
            await using var freshInput = new MemoryStream("fresh"u8.ToArray());
            var fresh = await storage.SaveAsync(freshInput, CancellationToken.None);

            await scope.ServiceProvider.GetRequiredService<PendingUploadCleanup>().RunAsync(CancellationToken.None);
            Assert.Equal(UploadScanStatus.Failed, await db.PendingUploads.AsNoTracking()
                .Where(item => item.Id == oldest.Id).Select(item => item.Status).SingleAsync());
            Assert.False(File.Exists(Path.Combine(storagePath, oldest.StorageReference)));
            Assert.False(File.Exists(Path.Combine(storagePath, orphan)));
            Assert.True(File.Exists(Path.Combine(storagePath, fresh)));
            Assert.Equal(19, await db.PendingUploads.CountAsync(item => item.UserId == user.Id &&
                item.Status == UploadScanStatus.Pending));

            var failedReferences = new List<string>();
            for (var index = 0; index < 205; index++)
            {
                await using var failedInput = new MemoryStream("failed"u8.ToArray());
                var reference = await storage.SaveAsync(failedInput, CancellationToken.None);
                failedReferences.Add(reference);
                db.PendingUploads.Add(new PendingUpload
                {
                    Id = Guid.NewGuid(), UserId = user.Id, TargetId = Guid.NewGuid(),
                    Kind = PendingUploadQueue.Document, FileName = "failed.pdf",
                    ContentType = "application/pdf", DocumentType = "BusinessRegistration",
                    StorageReference = reference, Status = UploadScanStatus.Failed,
                    CreatedAt = DateTimeOffset.UtcNow
                });
            }
            await db.SaveChangesAsync();
            await scope.ServiceProvider.GetRequiredService<PendingUploadCleanup>().RunAsync(CancellationToken.None);
            Assert.All(failedReferences, reference => Assert.False(File.Exists(Path.Combine(storagePath, reference))));

            await db.PendingUploads.Where(item => item.UserId == user.Id).ExecuteDeleteAsync();
            await db.Vendors.Where(item => item.Id == vendorId)
                .ExecuteUpdateAsync(setters => setters.SetProperty(item => item.Status, "Approved"));
            var imageAttempts = await Task.WhenAll(Enumerable.Range(0, 8).Select(async _ =>
            {
                await using var imageScope = factory.Services.CreateAsyncScope();
                await using var input = new MemoryStream("image"u8.ToArray());
                try
                {
                    await imageScope.ServiceProvider.GetRequiredService<PendingUploadQueue>().EnqueueAsync(
                        user.Id, productId, PendingUploadQueue.Image, "test.png", "image/png", null,
                        null, input, CancellationToken.None);
                    return true;
                }
                catch (UploadQueueFullException)
                {
                    return false;
                }
            }));
            Assert.Equal(6, imageAttempts.Count(value => value));

            var deletedPendingReference = await db.PendingUploads.Where(item => item.UserId == user.Id)
                .Select(item => item.StorageReference).FirstAsync();
            await db.PendingUploads.Where(item => item.UserId == user.Id).ExecuteDeleteAsync();
            while (await db.UploadFileDeletions.AnyAsync())
                await scope.ServiceProvider.GetRequiredService<PendingUploadCleanup>().RunAsync(CancellationToken.None);
            Assert.False(File.Exists(Path.Combine(storagePath, deletedPendingReference)));
            var files = scope.ServiceProvider.GetRequiredService<IFileStore>();
            await using var oldInput = new MemoryStream("old"u8.ToArray());
            await using var oldThumbnail = new MemoryStream("thumb"u8.ToArray());
            var orphanImage = await files.SaveAsync(UploadStorageArea.ProductImages, oldInput, oldThumbnail,
                CancellationToken.None);
            var orphanPath = Path.Combine(storagePath, "images", orphanImage);
            File.SetLastWriteTimeUtc(orphanPath, DateTime.UtcNow.AddHours(-25));
            await using var documentInput = new MemoryStream("old"u8.ToArray());
            var orphanDocument = await files.SaveAsync(UploadStorageArea.VendorDocuments, documentInput, null,
                CancellationToken.None);
            var orphanDocumentPath = Path.Combine(storagePath, "documents", orphanDocument);
            File.SetLastWriteTimeUtc(orphanDocumentPath, DateTime.UtcNow.AddHours(-25));
            string liveReference;
            await using (var transaction = await db.Database.BeginTransactionAsync())
            {
                await db.Database.ExecuteSqlRawAsync("SELECT pg_advisory_xact_lock_shared(831749105)");
                await using var liveInput = new MemoryStream("live"u8.ToArray());
                liveReference = await files.SaveAsync(UploadStorageArea.ProductImages, liveInput, null,
                    CancellationToken.None);
                var livePath = Path.Combine(storagePath, "images", liveReference);
                File.SetLastWriteTimeUtc(livePath, DateTime.UtcNow.AddHours(-25));
                async Task CleanupAsync()
                {
                    await using var cleanupScope = factory.Services.CreateAsyncScope();
                    await cleanupScope.ServiceProvider.GetRequiredService<PendingUploadCleanup>()
                        .RunAsync(CancellationToken.None);
                }
                var waiting = CleanupAsync();
                await Task.Delay(300);
                Assert.False(waiting.IsCompleted);
                db.ProductImages.Add(new ProductImage
                {
                    Id = Guid.NewGuid(), ProductId = productId, StorageReference = liveReference,
                    ContentType = "image/png", ScanStatus = UploadScanStatus.Clean, DisplayOrder = 0
                });
                await db.SaveChangesAsync();
                await transaction.CommitAsync();
                await waiting;
                Assert.True(File.Exists(livePath));
            }
            Assert.False(File.Exists(orphanPath));
            Assert.False(File.Exists(orphanPath + ".thumb"));
            Assert.False(File.Exists(orphanDocumentPath));
            await using (var transaction = await db.Database.BeginTransactionAsync())
            {
                await db.ProductImages.Where(item => item.ProductId == productId).ExecuteDeleteAsync();
                await transaction.RollbackAsync();
            }
            Assert.False(await db.UploadFileDeletions.AnyAsync(item => item.StorageReference == liveReference));
            Assert.True(File.Exists(Path.Combine(storagePath, "images", liveReference)));
            await db.ProductImages.Where(item => item.ProductId == productId).ExecuteDeleteAsync();
            Assert.True(await db.UploadFileDeletions.AnyAsync(item => item.StorageReference == liveReference));
            await scope.ServiceProvider.GetRequiredService<PendingUploadCleanup>().RunAsync(CancellationToken.None);
            Assert.False(File.Exists(Path.Combine(storagePath, "images", liveReference)));
            Assert.False(await db.UploadFileDeletions.AnyAsync(item => item.StorageReference == liveReference));
            await using (var transaction = await db.Database.BeginTransactionAsync())
            {
                await db.Database.ExecuteSqlInterpolatedAsync(
                    $"SELECT 1 FROM catalogue.\"Products\" WHERE \"Id\" = {productId} FOR UPDATE");
                async Task QueueImageAsync()
                {
                    await using var imageScope = factory.Services.CreateAsyncScope();
                    await using var input = new MemoryStream("image"u8.ToArray());
                    await imageScope.ServiceProvider.GetRequiredService<PendingUploadQueue>().EnqueueAsync(
                        user.Id, productId, PendingUploadQueue.Image, "test.png", "image/png", null,
                        null, input, CancellationToken.None);
                }
                var waiting = QueueImageAsync();
                await Task.Delay(300);
                Assert.False(waiting.IsCompleted);
                await db.Products.Where(item => item.Id == productId)
                    .ExecuteUpdateAsync(setters => setters.SetProperty(item => item.Status, "Pending approval"));
                await transaction.CommitAsync();
                await Assert.ThrowsAsync<UploadStateChangedException>(() => waiting);
            }
            await db.Vendors.Where(item => item.Id == vendorId)
                .ExecuteUpdateAsync(setters => setters.SetProperty(item => item.Status, "Draft"));
            await using (var transaction = await db.Database.BeginTransactionAsync())
            {
                await db.Database.ExecuteSqlInterpolatedAsync(
                    $"SELECT 1 FROM vendors.\"Vendors\" WHERE \"Id\" = {vendorId} FOR UPDATE");
                async Task QueueDocumentAsync()
                {
                    await using var documentScope = factory.Services.CreateAsyncScope();
                    await using var input = new MemoryStream("%PDF-test"u8.ToArray());
                    await documentScope.ServiceProvider.GetRequiredService<PendingUploadQueue>().EnqueueAsync(
                        user.Id, vendorId, PendingUploadQueue.Document, "test.pdf", "application/pdf",
                        "BusinessRegistration", null, input, CancellationToken.None);
                }
                var waiting = QueueDocumentAsync();
                await Task.Delay(300);
                Assert.False(waiting.IsCompleted);
                await db.Vendors.Where(item => item.Id == vendorId)
                    .ExecuteUpdateAsync(setters => setters.SetProperty(item => item.Status, "Approved"));
                await transaction.CommitAsync();
                await Assert.ThrowsAsync<UploadStateChangedException>(() => waiting);
            }
        }
        finally
        {
            await using var scope = factory.Services.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<ShopZaDbContext>();
            await db.Products.Where(item => item.Id == productId).ExecuteDeleteAsync();
            await db.Vendors.Where(item => item.Id == vendorId).ExecuteDeleteAsync();
            await db.Categories.Where(item => item.Id == categoryId).ExecuteDeleteAsync();
            await db.Users.Where(item => item.Id == user.Id).ExecuteDeleteAsync();
            if (Directory.Exists(storagePath)) Directory.Delete(storagePath, recursive: true);
        }
    }
}
