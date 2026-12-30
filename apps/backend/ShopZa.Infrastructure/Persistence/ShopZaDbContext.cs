using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.AspNetCore.DataProtection.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using ShopZa.Infrastructure.Identity;
using ShopZa.Infrastructure.Uploads;

namespace ShopZa.Infrastructure.Persistence;

public sealed class ShopZaDbContext(DbContextOptions<ShopZaDbContext> options)
    : IdentityDbContext<ShopZaUser, IdentityRole<Guid>, Guid>(options), IDataProtectionKeyContext
{
    public DbSet<DataProtectionKey> DataProtectionKeys => Set<DataProtectionKey>();
    public DbSet<OutboxMessage> OutboxMessages => Set<OutboxMessage>();
    public DbSet<CustomerSession> CustomerSessions => Set<CustomerSession>();
    public DbSet<AdminBootstrap> AdminBootstraps => Set<AdminBootstrap>();
    public DbSet<AdminSecurityEvent> AdminSecurityEvents => Set<AdminSecurityEvent>();
    public DbSet<AdminSession> AdminSessions => Set<AdminSession>();
    public DbSet<AdminAuthenticationState> AdminAuthenticationStates => Set<AdminAuthenticationState>();
    public DbSet<AdminMfaChallenge> AdminMfaChallenges => Set<AdminMfaChallenge>();
    public DbSet<AdminInvitation> AdminInvitations => Set<AdminInvitation>();
    public DbSet<AdminMfaRecoveryCode> AdminMfaRecoveryCodes => Set<AdminMfaRecoveryCode>();
    public DbSet<EmailVerification> EmailVerifications => Set<EmailVerification>();
    public DbSet<VerificationRateLimit> VerificationRateLimits => Set<VerificationRateLimit>();
    public DbSet<VerificationResendCooldown> VerificationResendCooldowns => Set<VerificationResendCooldown>();
    public DbSet<VendorRoleRequest> VendorRoleRequests => Set<VendorRoleRequest>();
    public DbSet<Cart> Carts => Set<Cart>();
    public DbSet<CartItem> CartItems => Set<CartItem>();
    public DbSet<CheckoutSession> CheckoutSessions => Set<CheckoutSession>();
    public DbSet<DeliveryQuote> DeliveryQuotes => Set<DeliveryQuote>();
    public DbSet<Order> Orders => Set<Order>();
    public DbSet<VendorOrder> VendorOrders => Set<VendorOrder>();
    public DbSet<OrderItem> OrderItems => Set<OrderItem>();
    public DbSet<OrderStatusHistory> OrderStatusHistory => Set<OrderStatusHistory>();
    public DbSet<Payment> Payments => Set<Payment>();
    public DbSet<WebhookEvent> WebhookEvents => Set<WebhookEvent>();
    public DbSet<VendorRegistration> VendorRegistrations => Set<VendorRegistration>();
    public DbSet<Vendor> Vendors => Set<Vendor>();
    public DbSet<VendorUser> VendorUsers => Set<VendorUser>();
    public DbSet<VendorDocument> VendorDocuments => Set<VendorDocument>();
    public DbSet<UploadRateLimit> UploadRateLimits => Set<UploadRateLimit>();
    public DbSet<PendingUpload> PendingUploads => Set<PendingUpload>();
    public DbSet<UploadFileDeletion> UploadFileDeletions => Set<UploadFileDeletion>();
    public DbSet<Store> Stores => Set<Store>();
    public DbSet<StoreServiceArea> StoreServiceAreas => Set<StoreServiceArea>();
    public DbSet<Category> Categories => Set<Category>();
    public DbSet<Product> Products => Set<Product>();
    public DbSet<ProductGroup> ProductGroups => Set<ProductGroup>();
    public DbSet<ProductImage> ProductImages => Set<ProductImage>();
    public DbSet<ProductVariant> ProductVariants => Set<ProductVariant>();
    public DbSet<InventoryItem> InventoryItems => Set<InventoryItem>();
    public DbSet<StockReservation> StockReservations => Set<StockReservation>();
    public DbSet<StockMovement> StockMovements => Set<StockMovement>();
    public DbSet<VendorMfaState> VendorMfaStates => Set<VendorMfaState>();
    public DbSet<VendorMfaChallenge> VendorMfaChallenges => Set<VendorMfaChallenge>();
    public DbSet<VendorMfaRecoveryCode> VendorMfaRecoveryCodes => Set<VendorMfaRecoveryCode>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);
        modelBuilder.HasDefaultSchema("platform");
        modelBuilder.HasSequence<long>("OrderNumberSequence", "orders").StartsAt(10001);
        modelBuilder.HasPostgresExtension("pg_trgm");
        modelBuilder.Entity<UploadFileDeletion>(entity =>
        {
            entity.ToTable("UploadFileDeletions", "platform");
            entity.HasKey(item => new { item.Area, item.StorageReference });
            entity.Property(item => item.Area).HasMaxLength(32);
            entity.Property(item => item.StorageReference).HasMaxLength(64);
            entity.HasIndex(item => item.CreatedAt);
        });
        modelBuilder.Entity<UploadRateLimit>(entity =>
        {
            entity.ToTable("UploadRateLimits", "platform");
            entity.HasKey(limit => limit.UserId);
            entity.HasOne<ShopZaUser>().WithMany().HasForeignKey(limit => limit.UserId)
                .OnDelete(DeleteBehavior.Cascade);
        });
        modelBuilder.Entity<PendingUpload>(entity =>
        {
            entity.ToTable("PendingUploads", "platform");
            entity.HasKey(upload => upload.Id);
            entity.Property(upload => upload.Kind).HasMaxLength(32).IsRequired();
            entity.Property(upload => upload.FileName).HasMaxLength(255).IsRequired();
            entity.Property(upload => upload.ContentType).HasMaxLength(100).IsRequired();
            entity.Property(upload => upload.StorageReference).HasMaxLength(64).IsRequired();
            entity.Property(upload => upload.DocumentType).HasMaxLength(50);
            entity.Property(upload => upload.ExpectedReference).HasMaxLength(64);
            entity.Property(upload => upload.Status).HasMaxLength(16).IsRequired();
            entity.HasIndex(upload => upload.StorageReference).IsUnique();
            entity.HasIndex(upload => new { upload.UserId, upload.Status });
            entity.HasIndex(upload => new { upload.Status, upload.CreatedAt });
            entity.HasOne<ShopZaUser>().WithMany().HasForeignKey(upload => upload.UserId)
                .OnDelete(DeleteBehavior.Cascade);
        });
        modelBuilder.Entity<ShopZaUser>(entity =>
        {
            entity.ToTable("Users", "identity");
            entity.Property(user => user.FirstName).HasMaxLength(100).IsRequired();
            entity.Property(user => user.LastName).HasMaxLength(100).IsRequired();
            entity.Property(user => user.Status).HasMaxLength(40).IsRequired();
            entity.HasIndex(user => user.NormalizedEmail).IsUnique();
        });
        modelBuilder.Entity<IdentityRole<Guid>>(entity =>
        {
            entity.ToTable("Roles", "identity");
            entity.HasData(new IdentityRole<Guid>
            {
                Id = Guid.Parse("019b3f00-0000-7000-8000-000000000001"),
                Name = "Customer",
                NormalizedName = "CUSTOMER",
                ConcurrencyStamp = "019b3f00-0000-7000-8000-000000000002"
            }, new IdentityRole<Guid>
            {
                Id = Guid.Parse("019b3f00-0000-7000-8000-000000000003"),
                Name = "Vendor",
                NormalizedName = "VENDOR",
                ConcurrencyStamp = "019b3f00-0000-7000-8000-000000000004"
            }, new IdentityRole<Guid>
            {
                Id = Guid.Parse("019b3f00-0000-7000-8000-000000000005"),
                Name = "Administrator",
                NormalizedName = "ADMINISTRATOR",
                ConcurrencyStamp = "019b3f00-0000-7000-8000-000000000006"
            }, new IdentityRole<Guid>
            {
                Id = Guid.Parse("019b3f00-0000-7000-8000-000000000007"),
                Name = "SuperAdministrator",
                NormalizedName = "SUPERADMINISTRATOR",
                ConcurrencyStamp = "019b3f00-0000-7000-8000-000000000008"
            }, new IdentityRole<Guid>
            {
                Id = Guid.Parse("019b3f00-0000-7000-8000-000000000009"),
                Name = "VendorStaff",
                NormalizedName = "VENDORSTAFF",
                ConcurrencyStamp = "019b3f00-0000-7000-8000-00000000000a"
            }, new IdentityRole<Guid>
            {
                Id = Guid.Parse("019b3f00-0000-7000-8000-00000000000b"),
                Name = "VendorApplicant",
                NormalizedName = "VENDORAPPLICANT",
                ConcurrencyStamp = "019b3f00-0000-7000-8000-00000000000c"
            });
        });
        modelBuilder.Entity<AdminBootstrap>(entity =>
        {
            entity.ToTable("AdminBootstrap", "identity", table =>
                table.HasCheckConstraint("CK_AdminBootstrap_Singleton", "\"Id\" = 1"));
            entity.HasKey(bootstrap => bootstrap.Id);
            entity.Property(bootstrap => bootstrap.Id).ValueGeneratedNever();
        });
        modelBuilder.Entity<AdminSecurityEvent>(entity =>
        {
            entity.ToTable("AdminSecurityEvents", "identity");
            entity.HasKey(audit => audit.Id);
            entity.Property(audit => audit.Event).HasMaxLength(100).IsRequired();
            entity.Property(audit => audit.Reason).HasMaxLength(1000);
            entity.HasIndex(audit => audit.CreatedAt);
        });
        modelBuilder.Entity<AdminSession>(entity =>
        {
            entity.ToTable("AdminSessions", "identity");
            entity.HasKey(session => session.KeyHash);
            entity.Property(session => session.KeyHash).HasMaxLength(64);
            entity.Property(session => session.ProtectedTicket).IsRequired();
            entity.HasIndex(session => session.ExpiresAt);
        });
        modelBuilder.Entity<AdminAuthenticationState>(entity =>
        {
            entity.ToTable("AdminAuthenticationStates", "identity");
            entity.HasKey(state => state.UserId);
            entity.HasOne<ShopZaUser>().WithMany().HasForeignKey(state => state.UserId).OnDelete(DeleteBehavior.Cascade);
        });
        modelBuilder.Entity<VendorMfaState>(entity =>
        {
            entity.ToTable("VendorMfaStates", "identity");
            entity.HasKey(state => state.UserId);
            entity.HasOne<ShopZaUser>().WithMany().HasForeignKey(state => state.UserId).OnDelete(DeleteBehavior.Cascade);
        });
        modelBuilder.Entity<VendorMfaChallenge>(entity =>
        {
            entity.ToTable("VendorMfaChallenges", "identity");
            entity.HasKey(challenge => challenge.KeyHash);
            entity.Property(challenge => challenge.KeyHash).HasMaxLength(64);
            entity.Property(challenge => challenge.SecurityStamp).HasMaxLength(256).IsRequired();
            entity.HasIndex(challenge => challenge.ExpiresAt);
            entity.HasOne<ShopZaUser>().WithMany().HasForeignKey(challenge => challenge.UserId).OnDelete(DeleteBehavior.Cascade);
        });
        modelBuilder.Entity<VendorMfaRecoveryCode>(entity =>
        {
            entity.ToTable("VendorMfaRecoveryCodes", "identity");
            entity.HasKey(code => new { code.UserId, code.CodeHash });
            entity.Property(code => code.CodeHash).HasMaxLength(64);
            entity.HasOne<ShopZaUser>().WithMany().HasForeignKey(code => code.UserId).OnDelete(DeleteBehavior.Cascade);
        });
        modelBuilder.Entity<AdminMfaChallenge>(entity =>
        {
            entity.ToTable("AdminMfaChallenges", "identity");
            entity.HasKey(challenge => challenge.KeyHash);
            entity.Property(challenge => challenge.KeyHash).HasMaxLength(64);
            entity.Property(challenge => challenge.SecurityStamp).HasMaxLength(256).IsRequired();
            entity.HasIndex(challenge => challenge.ExpiresAt);
            entity.HasOne<ShopZaUser>().WithMany().HasForeignKey(challenge => challenge.UserId).OnDelete(DeleteBehavior.Cascade);
        });
        modelBuilder.Entity<AdminInvitation>(entity =>
        {
            entity.ToTable("AdminInvitations", "identity");
            entity.HasKey(invitation => invitation.Id);
            entity.Property(invitation => invitation.Email).HasMaxLength(256).IsRequired();
            entity.Property(invitation => invitation.NormalizedEmail).HasMaxLength(256).IsRequired();
            entity.Property(invitation => invitation.Role).HasMaxLength(40).IsRequired();
            entity.Property(invitation => invitation.Reason).HasMaxLength(1000).IsRequired();
            entity.Property(invitation => invitation.TokenHash).HasMaxLength(64).IsRequired();
            entity.HasIndex(invitation => invitation.TokenHash).IsUnique();
            entity.HasIndex(invitation => invitation.NormalizedEmail);
            entity.HasIndex(invitation => invitation.ExpiresAt);
            entity.HasOne<ShopZaUser>().WithMany().HasForeignKey(invitation => invitation.InvitedBy)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<ShopZaUser>().WithMany().HasForeignKey(invitation => invitation.TargetUserId)
                .OnDelete(DeleteBehavior.Cascade);
            entity.HasOne<ShopZaUser>().WithMany().HasForeignKey(invitation => invitation.EnrollingUserId)
                .OnDelete(DeleteBehavior.Cascade);
        });
        modelBuilder.Entity<AdminMfaRecoveryCode>(entity =>
        {
            entity.ToTable("AdminMfaRecoveryCodes", "identity");
            entity.HasKey(code => new { code.UserId, code.CodeHash });
            entity.Property(code => code.CodeHash).HasMaxLength(64).IsRequired();
            entity.HasOne<ShopZaUser>().WithMany().HasForeignKey(code => code.UserId).OnDelete(DeleteBehavior.Cascade);
        });
        modelBuilder.Entity<IdentityUserRole<Guid>>().ToTable("UserRoles", "identity");
        modelBuilder.Entity<IdentityUserClaim<Guid>>().ToTable("UserClaims", "identity");
        modelBuilder.Entity<IdentityUserLogin<Guid>>().ToTable("UserLogins", "identity");
        modelBuilder.Entity<IdentityUserToken<Guid>>().ToTable("UserTokens", "identity");
        modelBuilder.Entity<IdentityRoleClaim<Guid>>().ToTable("RoleClaims", "identity");
        modelBuilder.Entity<CustomerSession>(entity =>
        {
            entity.ToTable("CustomerSessions", "identity");
            entity.HasKey(session => session.KeyHash);
            entity.Property(session => session.KeyHash).HasMaxLength(64);
            entity.Property(session => session.ProtectedTicket).IsRequired();
            entity.Property(session => session.Portal).HasMaxLength(20);
            entity.HasIndex(session => session.ExpiresAt);
            entity.HasIndex(session => new { session.UserId, session.Portal });
        });
        modelBuilder.Entity<EmailVerification>(entity =>
        {
            entity.ToTable("EmailVerifications", "identity");
            entity.HasKey(code => code.UserId);
            entity.Property(code => code.CodeHash).HasMaxLength(64).IsRequired();
            entity.Property(code => code.ProtectedCode).IsRequired();
            entity.HasIndex(code => code.CodeHash).IsUnique();
            entity.HasOne<ShopZaUser>().WithMany().HasForeignKey(code => code.UserId).OnDelete(DeleteBehavior.Cascade);
        });
        modelBuilder.Entity<VerificationRateLimit>(entity =>
        {
            entity.ToTable("VerificationRateLimits", "identity");
            entity.HasKey(limit => limit.Id);
            entity.Property(limit => limit.Id).ValueGeneratedNever();
        });
        modelBuilder.Entity<VerificationResendCooldown>(entity =>
        {
            entity.ToTable("VerificationResendCooldowns", "identity");
            entity.HasKey(cooldown => cooldown.EmailKey);
            entity.Property(cooldown => cooldown.EmailKey).HasMaxLength(64);
            entity.HasIndex(cooldown => cooldown.NextAllowedAt);
        });
        modelBuilder.Entity<VendorRoleRequest>(entity =>
        {
            entity.ToTable("VendorRoleRequests", "identity");
            entity.HasKey(request => request.UserId);
            entity.Property(request => request.Status).HasMaxLength(40).IsRequired();
            entity.HasOne<ShopZaUser>().WithMany().HasForeignKey(request => request.UserId).OnDelete(DeleteBehavior.Cascade);
        });
        modelBuilder.Entity<VendorRegistration>(entity =>
        {
            entity.ToTable("VendorRegistrations", "identity");
            entity.HasKey(registration => registration.UserId);
            entity.Property(registration => registration.TermsUrl).HasMaxLength(2048).IsRequired();
            entity.Property(registration => registration.TermsVersion).HasMaxLength(100).IsRequired();
            entity.Property(registration => registration.PrivacyUrl).HasMaxLength(2048).IsRequired();
            entity.Property(registration => registration.PrivacyVersion).HasMaxLength(100).IsRequired();
            entity.Property(registration => registration.ConsentText).HasMaxLength(2000).IsRequired();
            entity.Property(registration => registration.ConsentVersion).HasMaxLength(100).IsRequired();
            entity.HasOne<ShopZaUser>().WithMany().HasForeignKey(registration => registration.UserId).OnDelete(DeleteBehavior.Cascade);
        });
        modelBuilder.Entity<Vendor>(entity =>
        {
            entity.ToTable("Vendors", "vendors");
            entity.HasKey(vendor => vendor.Id);
            entity.Property(vendor => vendor.BusinessName).HasMaxLength(150).IsRequired();
            entity.Property(vendor => vendor.TradingName).HasMaxLength(100).IsRequired();
            entity.Property(vendor => vendor.RegistrationNumber).HasMaxLength(40).IsRequired();
            entity.Property(vendor => vendor.VatNumber).HasMaxLength(10);
            entity.Property(vendor => vendor.BusinessType).HasMaxLength(40).IsRequired();
            entity.Property(vendor => vendor.ContactPerson).HasMaxLength(150).IsRequired();
            entity.Property(vendor => vendor.Email).HasMaxLength(256).IsRequired();
            entity.Property(vendor => vendor.PhoneNumber).HasMaxLength(40).IsRequired();
            entity.Property(vendor => vendor.BusinessAddress).HasMaxLength(300);
            entity.Property(vendor => vendor.City).HasMaxLength(100).IsRequired();
            entity.Property(vendor => vendor.Province).HasMaxLength(40).IsRequired();
            entity.Property(vendor => vendor.Status).HasMaxLength(40).IsRequired();
            entity.Property(vendor => vendor.VerificationStatus).HasMaxLength(40).IsRequired();
            entity.Property(vendor => vendor.AgreementVersion).HasMaxLength(100).IsRequired();
            entity.Property(vendor => vendor.ReviewReason).HasMaxLength(1000);
            entity.HasIndex(vendor => vendor.Status);
            entity.HasIndex(vendor => vendor.UpdatedAt);
        });
        modelBuilder.Entity<VendorUser>(entity =>
        {
            entity.ToTable("VendorUsers", "vendors");
            entity.HasKey(member => member.Id);
            entity.Property(member => member.Role).HasMaxLength(40).IsRequired();
            entity.Property(member => member.Status).HasMaxLength(40).IsRequired();
            entity.HasIndex(member => member.UserId).IsUnique();
            entity.HasIndex(member => new { member.VendorId, member.UserId }).IsUnique();
            entity.HasOne<Vendor>().WithMany().HasForeignKey(member => member.VendorId).OnDelete(DeleteBehavior.Cascade);
            entity.HasOne<ShopZaUser>().WithMany().HasForeignKey(member => member.UserId).OnDelete(DeleteBehavior.Cascade);
        });
        modelBuilder.Entity<VendorDocument>(entity =>
        {
            entity.ToTable("VendorDocuments", "vendors");
            entity.HasKey(document => document.Id);
            entity.Property(document => document.DocumentType).HasMaxLength(80).IsRequired();
            entity.Property(document => document.StorageReference).HasMaxLength(64).IsRequired();
            entity.Property(document => document.FileName).HasMaxLength(255).IsRequired();
            entity.Property(document => document.ContentType).HasMaxLength(100).IsRequired();
            entity.Property(document => document.ScanStatus).HasMaxLength(16)
                .HasDefaultValue(UploadScanStatus.Pending).IsRequired();
            entity.Property(document => document.VerificationStatus).HasMaxLength(40).IsRequired();
            entity.Property(document => document.ReviewNote).HasMaxLength(1000);
            entity.HasIndex(document => document.StorageReference).IsUnique();
            entity.HasIndex(document => new { document.VendorId, document.DocumentType }).IsUnique();
            entity.HasOne<Vendor>().WithMany().HasForeignKey(document => document.VendorId).OnDelete(DeleteBehavior.Cascade);
        });
        modelBuilder.Entity<Store>(entity =>
        {
            entity.ToTable("Stores", "stores");
            entity.HasKey(store => store.Id);
            entity.Property(store => store.Name).HasMaxLength(80).IsRequired();
            entity.Property(store => store.Slug).HasMaxLength(140).IsRequired();
            entity.Property(store => store.Address).HasMaxLength(300).IsRequired();
            entity.Property(store => store.City).HasMaxLength(100).IsRequired();
            entity.Property(store => store.Province).HasMaxLength(40).IsRequired();
            entity.Property(store => store.PostalCode).HasMaxLength(10);
            entity.Property(store => store.PhoneNumber).HasMaxLength(40).IsRequired();
            entity.Property(store => store.MainCategory).HasMaxLength(100).IsRequired();
            entity.Property(store => store.OperatingHours).HasColumnType("jsonb").IsRequired();
            entity.Property(store => store.Status).HasMaxLength(40).IsRequired();
            entity.Property(store => store.ReviewReason).HasMaxLength(1000);
            entity.HasIndex(store => store.Slug).IsUnique();
            entity.HasIndex(store => store.Name).HasMethod("GIN").HasOperators("gin_trgm_ops");
            entity.HasIndex(store => new { store.VendorId, store.Status });
            entity.HasOne<Vendor>().WithMany().HasForeignKey(store => store.VendorId).OnDelete(DeleteBehavior.Cascade);
        });
        modelBuilder.Entity<StoreServiceArea>(entity =>
        {
            entity.ToTable("StoreServiceAreas", "stores");
            entity.HasKey(area => area.Id);
            entity.Property(area => area.AreaType).HasMaxLength(40).IsRequired();
            entity.Property(area => area.AreaValue).HasMaxLength(150).IsRequired();
            entity.HasIndex(area => new { area.StoreId, area.AreaType, area.AreaValue }).IsUnique();
            entity.HasOne<Store>().WithMany().HasForeignKey(area => area.StoreId).OnDelete(DeleteBehavior.Cascade);
        });
        modelBuilder.Entity<Category>(entity =>
        {
            entity.ToTable("Categories", "catalogue");
            entity.HasKey(category => category.Id);
            entity.Property(category => category.Name).HasMaxLength(100).IsRequired();
            entity.Property(category => category.Description).HasMaxLength(1000);
            entity.Property(category => category.Slug).HasMaxLength(120).IsRequired();
            entity.HasIndex(category => category.Slug).IsUnique();
            entity.HasIndex(category => new { category.ParentCategoryId, category.DisplayOrder });
            entity.HasOne<Category>().WithMany().HasForeignKey(category => category.ParentCategoryId)
                .OnDelete(DeleteBehavior.Restrict);
        });
        modelBuilder.Entity<ProductGroup>(entity =>
        {
            entity.ToTable("ProductGroups", "catalogue");
            entity.HasKey(group => group.Id);
            entity.Property(group => group.Name).HasMaxLength(160).IsRequired();
            entity.Property(group => group.Gtin).HasMaxLength(14);
            entity.HasIndex(group => group.Gtin).IsUnique().HasFilter("\"Gtin\" IS NOT NULL");
            entity.HasOne<Category>().WithMany().HasForeignKey(group => group.CategoryId)
                .OnDelete(DeleteBehavior.Restrict);
        });
        modelBuilder.Entity<Product>(entity =>
        {
            entity.ToTable("Products", "catalogue", table =>
            {
                table.HasCheckConstraint("CK_Products_WeightKg",
                    "\"WeightKg\" IS NULL OR (\"WeightKg\" >= 0.001 AND \"WeightKg\" <= 30)");
                table.HasCheckConstraint("CK_Products_PackedLengthCm",
                    "\"PackedLengthCm\" IS NULL OR (\"PackedLengthCm\" >= 0.01 AND \"PackedLengthCm\" <= 120)");
                table.HasCheckConstraint("CK_Products_PackedWidthCm",
                    "\"PackedWidthCm\" IS NULL OR (\"PackedWidthCm\" >= 0.01 AND \"PackedWidthCm\" <= 120)");
                table.HasCheckConstraint("CK_Products_PackedHeightCm",
                    "\"PackedHeightCm\" IS NULL OR (\"PackedHeightCm\" >= 0.01 AND \"PackedHeightCm\" <= 120)");
            });
            entity.HasKey(product => product.Id);
            entity.Property(product => product.Name).HasMaxLength(120).IsRequired();
            entity.Property(product => product.Slug).HasMaxLength(180).IsRequired();
            entity.Property(product => product.Description).HasMaxLength(2000).IsRequired();
            entity.Property(product => product.Sku).HasMaxLength(80).IsRequired();
            entity.Property(product => product.Gtin).HasMaxLength(14);
            entity.Property(product => product.Brand).HasMaxLength(100);
            entity.Property(product => product.Price).HasPrecision(12, 2);
            entity.Property(product => product.CompareAtPrice).HasPrecision(12, 2);
            entity.Property(product => product.WeightKg).HasPrecision(8, 3);
            entity.Property(product => product.PackedLengthCm).HasPrecision(8, 2);
            entity.Property(product => product.PackedWidthCm).HasPrecision(8, 2);
            entity.Property(product => product.PackedHeightCm).HasPrecision(8, 2);
            entity.Property(product => product.VatCategory).HasMaxLength(20).IsRequired();
            entity.Property(product => product.Status).HasMaxLength(40).IsRequired();
            entity.Property(product => product.SearchVector)
                .HasColumnType("tsvector")
                .HasComputedColumnSql(
                    "setweight(to_tsvector('simple', coalesce(\"Name\", '')), 'A') || " +
                    "setweight(to_tsvector('simple', coalesce(\"Brand\", '')), 'B') || " +
                    "setweight(to_tsvector('simple', coalesce(\"Sku\", '')), 'B') || " +
                    "setweight(to_tsvector('simple', coalesce(\"Description\", '')), 'C')", stored: true);
            entity.Property(product => product.ReviewReason).HasMaxLength(1000);
            entity.HasIndex(product => product.Slug).IsUnique();
            entity.HasIndex(product => new { product.StoreId, product.Sku }).IsUnique();
            entity.HasIndex(product => new { product.Status, product.UpdatedAt });
            entity.HasIndex(product => product.Gtin);
            entity.HasIndex(product => product.SearchVector).HasMethod("GIN");
            entity.HasIndex(product => product.Name).HasMethod("GIN").HasOperators("gin_trgm_ops");
            entity.HasIndex(product => product.Brand).HasMethod("GIN").HasOperators("gin_trgm_ops")
                .HasFilter("\"Brand\" IS NOT NULL");
            entity.HasAlternateKey(product => new { product.Id, product.StoreId });
            entity.HasOne<Store>().WithMany().HasForeignKey(product => product.StoreId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<Category>().WithMany().HasForeignKey(product => product.CategoryId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<ProductGroup>().WithMany().HasForeignKey(product => product.ProductGroupId)
                .OnDelete(DeleteBehavior.SetNull);
            entity.HasOne<ShopZaUser>().WithMany().HasForeignKey(product => product.ReviewedBy)
                .OnDelete(DeleteBehavior.Restrict);
        });
        modelBuilder.Entity<ProductImage>(entity =>
        {
            entity.ToTable("ProductImages", "catalogue");
            entity.HasKey(image => image.Id);
            entity.Property(image => image.StorageReference).HasMaxLength(64).IsRequired();
            entity.Property(image => image.ContentType).HasMaxLength(100).IsRequired();
            entity.Property(image => image.ScanStatus).HasMaxLength(16)
                .HasDefaultValue(UploadScanStatus.Pending).IsRequired();
            entity.HasIndex(image => image.StorageReference).IsUnique();
            entity.HasIndex(image => new { image.ProductId, image.DisplayOrder }).IsUnique();
            entity.HasOne<Product>().WithMany().HasForeignKey(image => image.ProductId).OnDelete(DeleteBehavior.Cascade);
        });
        modelBuilder.Entity<ProductVariant>(entity =>
        {
            entity.ToTable("ProductVariants", "catalogue");
            entity.HasKey(variant => variant.Id);
            entity.Property(variant => variant.Sku).HasMaxLength(80).IsRequired();
            entity.Property(variant => variant.Name).HasMaxLength(120).IsRequired();
            entity.Property(variant => variant.Attributes).HasColumnType("jsonb").IsRequired();
            entity.Property(variant => variant.PriceOverride).HasPrecision(12, 2);
            entity.HasIndex(variant => new { variant.ProductId, variant.Sku }).IsUnique();
            entity.HasAlternateKey(variant => new { variant.Id, variant.ProductId });
            entity.HasOne<Product>().WithMany().HasForeignKey(variant => variant.ProductId).OnDelete(DeleteBehavior.Cascade);
        });
        modelBuilder.Entity<InventoryItem>(entity =>
        {
            entity.ToTable("InventoryItems", "inventory", table =>
            {
                table.HasCheckConstraint("CK_InventoryItems_Quantities",
                    "\"PhysicalQuantity\" >= 0 AND \"ReservedQuantity\" >= 0 AND \"PhysicalQuantity\" >= \"ReservedQuantity\"");
            });
            entity.HasKey(item => item.Id);
            entity.HasIndex(item => new { item.ProductId, item.StoreId })
                .IsUnique().HasFilter("\"VariantId\" IS NULL");
            entity.HasIndex(item => new { item.ProductId, item.StoreId, item.VariantId })
                .IsUnique().HasFilter("\"VariantId\" IS NOT NULL");
            entity.HasOne<Product>().WithMany()
                .HasForeignKey(item => new { item.ProductId, item.StoreId })
                .HasPrincipalKey(product => new { product.Id, product.StoreId })
                .OnDelete(DeleteBehavior.Cascade);
            entity.HasOne<Store>().WithMany().HasForeignKey(item => item.StoreId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<ProductVariant>().WithMany()
                .HasForeignKey(item => new { item.VariantId, item.ProductId })
                .HasPrincipalKey(variant => new { variant.Id, variant.ProductId })
                .OnDelete(DeleteBehavior.Restrict);
        });
        modelBuilder.Entity<StockReservation>(entity =>
        {
            entity.ToTable("StockReservations", "inventory", table =>
            {
                table.HasCheckConstraint("CK_StockReservations_Quantity", "\"Quantity\" > 0");
                table.HasCheckConstraint("CK_StockReservations_Status",
                    "\"Status\" IN ('Active', 'Converted', 'Released', 'Expired')");
            });
            entity.HasKey(reservation => reservation.Id);
            entity.Property(reservation => reservation.Status).HasMaxLength(40).IsRequired();
            entity.HasIndex(reservation => new { reservation.Status, reservation.ExpiresAt });
            entity.HasIndex(reservation => new { reservation.CheckoutSessionId, reservation.InventoryItemId })
                .IsUnique();
            entity.HasIndex(reservation => reservation.OrderId);
            entity.HasOne<InventoryItem>().WithMany()
                .HasForeignKey(reservation => reservation.InventoryItemId)
                .OnDelete(DeleteBehavior.Restrict);
        });
        modelBuilder.Entity<StockMovement>(entity =>
        {
            entity.ToTable("StockMovements", "inventory");
            entity.HasKey(movement => movement.Id);
            entity.Property(movement => movement.MovementType).HasMaxLength(40).IsRequired();
            entity.Property(movement => movement.Reference).HasMaxLength(500).IsRequired();
            entity.HasIndex(movement => new { movement.InventoryItemId, movement.CreatedAt });
            entity.HasOne<InventoryItem>().WithMany().HasForeignKey(movement => movement.InventoryItemId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<ShopZaUser>().WithMany().HasForeignKey(movement => movement.CreatedBy)
                .OnDelete(DeleteBehavior.Restrict);
        });
        modelBuilder.Entity<OutboxMessage>(entity =>
        {
            entity.ToTable("OutboxMessages", "platform");
            entity.Property(message => message.Type).HasMaxLength(100).IsRequired();
            entity.Property(message => message.Payload).HasColumnType("jsonb").IsRequired();
            entity.HasIndex(message => message.CreatedAt)
                .HasFilter("\"ProcessedAt\" IS NULL");
        });
        modelBuilder.Entity<Cart>(entity =>
        {
            entity.ToTable("Carts", "shopping");
            entity.HasKey(cart => cart.Id);
            entity.Property(cart => cart.GuestTokenHash).HasMaxLength(64);
            entity.HasIndex(cart => cart.CustomerId).IsUnique().HasFilter("\"CustomerId\" IS NOT NULL");
            entity.HasIndex(cart => cart.GuestTokenHash).IsUnique().HasFilter("\"GuestTokenHash\" IS NOT NULL");
        });
        modelBuilder.Entity<CartItem>(entity =>
        {
            entity.ToTable("CartItems", "shopping", table =>
                table.HasCheckConstraint("CK_CartItems_PositiveQuantity", "\"Quantity\" > 0"));
            entity.HasKey(item => item.Id);
            entity.Property(item => item.Quantity).IsRequired();
            entity.HasIndex(item => new { item.CartId, item.ProductId, item.VariantId }).IsUnique().AreNullsDistinct(false);
            entity.HasOne(item => item.Cart).WithMany(cart => cart.Items).HasForeignKey(item => item.CartId).OnDelete(DeleteBehavior.Cascade);
        });
        modelBuilder.Entity<CheckoutSession>(entity =>
        {
            entity.ToTable("CheckoutSessions", "shopping");
            entity.HasKey(session => session.Id);
            entity.Property(session => session.GuestTokenHash).HasMaxLength(64);
            entity.Property(session => session.CartSnapshot).HasColumnType("jsonb").IsRequired();
            entity.Property(session => session.DeliveryAddressSnapshot).HasColumnType("jsonb");
            entity.Property(session => session.QuoteTotals).HasColumnType("jsonb").IsRequired();
            entity.Property(session => session.Status).HasMaxLength(40).IsRequired();
            entity.Property(session => session.IdempotencyKey).HasMaxLength(200);
            entity.HasIndex(session => session.QuoteExpiresAt);
            entity.HasIndex(session => new { session.CustomerId, session.CreatedAt });
            entity.HasIndex(session => session.GuestTokenHash);
            entity.HasIndex(session => session.IdempotencyKey).IsUnique()
                .HasFilter("\"IdempotencyKey\" IS NOT NULL");
        });
        modelBuilder.Entity<DeliveryQuote>(entity =>
        {
            entity.ToTable("DeliveryQuotes", "deliveries", table =>
                table.HasCheckConstraint("CK_DeliveryQuotes_Amount", "\"Amount\" IS NULL OR \"Amount\" >= 0"));
            entity.HasKey(quote => quote.Id);
            entity.Property(quote => quote.ProviderCode).HasMaxLength(40).IsRequired();
            entity.Property(quote => quote.Amount).HasPrecision(12, 2);
            entity.Property(quote => quote.Currency).HasMaxLength(3).IsRequired();
            entity.Property(quote => quote.Status).HasMaxLength(40).IsRequired();
            entity.Property(quote => quote.UnavailableReason).HasMaxLength(300);
            entity.Property(quote => quote.ProviderQuoteReference).HasMaxLength(200);
            entity.HasIndex(quote => new { quote.CheckoutSessionId, quote.StoreId }).IsUnique();
            entity.HasIndex(quote => quote.ExpiresAt);
            entity.HasOne<CheckoutSession>().WithMany()
                .HasForeignKey(quote => quote.CheckoutSessionId).OnDelete(DeleteBehavior.Cascade);
        });
        modelBuilder.Entity<Order>(entity =>
        {
            entity.ToTable("Orders", "orders", table =>
                table.HasCheckConstraint("CK_Orders_NonNegativeTotals",
                    "\"Subtotal\" >= 0 AND \"DeliveryTotal\" >= 0 AND \"DiscountTotal\" >= 0 AND \"VatTotal\" >= 0 AND \"GrandTotal\" >= 0"));
            entity.HasKey(order => order.Id);
            entity.Property(order => order.OrderNumber).HasMaxLength(40).IsRequired();
            entity.Property(order => order.DeliveryAddressSnapshot).HasColumnType("jsonb");
            entity.Property(order => order.Subtotal).HasPrecision(12, 2);
            entity.Property(order => order.DeliveryTotal).HasPrecision(12, 2);
            entity.Property(order => order.DiscountTotal).HasPrecision(12, 2);
            entity.Property(order => order.VatTotal).HasPrecision(12, 2);
            entity.Property(order => order.GrandTotal).HasPrecision(12, 2);
            entity.Property(order => order.Currency).HasMaxLength(3).IsRequired();
            entity.Property(order => order.PaymentStatus).HasMaxLength(40).IsRequired();
            entity.Property(order => order.OrderStatus).HasMaxLength(40).IsRequired();
            entity.HasIndex(order => order.CheckoutSessionId).IsUnique();
            entity.HasIndex(order => order.OrderNumber).IsUnique();
        });
        modelBuilder.Entity<VendorOrder>(entity =>
        {
            entity.ToTable("VendorOrders", "orders", table =>
                table.HasCheckConstraint("CK_VendorOrders_NonNegativeAmounts",
                    "\"Subtotal\" >= 0 AND \"DeliveryFee\" >= 0 AND (\"CommissionAmount\" IS NULL OR \"CommissionAmount\" >= 0) AND (\"VendorPayableAmount\" IS NULL OR \"VendorPayableAmount\" >= 0)"));
            entity.HasKey(order => order.Id);
            entity.Property(order => order.VendorOrderNumber).HasMaxLength(50).IsRequired();
            entity.Property(order => order.Subtotal).HasPrecision(12, 2);
            entity.Property(order => order.DeliveryFee).HasPrecision(12, 2);
            entity.Property(order => order.CommissionAmount).HasPrecision(12, 2);
            entity.Property(order => order.VendorPayableAmount).HasPrecision(12, 2);
            entity.Property(order => order.DeliveryMethod).HasMaxLength(40).IsRequired();
            entity.Property(order => order.Status).HasMaxLength(40).IsRequired();
            entity.HasIndex(order => new { order.OrderId, order.StoreId }).IsUnique();
            entity.HasIndex(order => order.VendorOrderNumber).IsUnique();
            entity.HasIndex(order => order.VendorId);
            entity.HasOne<Order>().WithMany().HasForeignKey(order => order.OrderId)
                .OnDelete(DeleteBehavior.Cascade);
        });
        modelBuilder.Entity<OrderItem>(entity =>
        {
            entity.ToTable("OrderItems", "orders", table =>
                table.HasCheckConstraint("CK_OrderItems_PositiveQuantity", "\"Quantity\" > 0"));
            entity.HasKey(item => item.Id);
            entity.Property(item => item.ProductNameSnapshot).HasMaxLength(200).IsRequired();
            entity.Property(item => item.SkuSnapshot).HasMaxLength(100);
            entity.Property(item => item.UnitPrice).HasPrecision(12, 2);
            entity.Property(item => item.LineTotal).HasPrecision(12, 2);
            entity.Property(item => item.VatRate).HasPrecision(5, 2);
            entity.Property(item => item.VatAmount).HasPrecision(12, 2);
            entity.Property(item => item.VariantSnapshot).HasColumnType("jsonb");
            entity.HasIndex(item => item.VendorOrderId);
            entity.HasOne<VendorOrder>().WithMany().HasForeignKey(item => item.VendorOrderId)
                .OnDelete(DeleteBehavior.Cascade);
        });
        modelBuilder.Entity<OrderStatusHistory>(entity =>
        {
            entity.ToTable("OrderStatusHistory", "orders", table =>
                table.HasCheckConstraint("CK_OrderStatusHistory_OneOrder",
                    "(\"OrderId\" IS NOT NULL AND \"VendorOrderId\" IS NULL) OR (\"OrderId\" IS NULL AND \"VendorOrderId\" IS NOT NULL)"));
            entity.HasKey(history => history.Id);
            entity.Property(history => history.PreviousStatus).HasMaxLength(40);
            entity.Property(history => history.NewStatus).HasMaxLength(40).IsRequired();
            entity.Property(history => history.Reason).HasMaxLength(500);
            entity.HasIndex(history => history.OrderId);
            entity.HasIndex(history => history.VendorOrderId);
            entity.HasOne<Order>().WithMany().HasForeignKey(history => history.OrderId)
                .OnDelete(DeleteBehavior.Cascade);
            entity.HasOne<VendorOrder>().WithMany().HasForeignKey(history => history.VendorOrderId)
                .OnDelete(DeleteBehavior.Cascade);
        });
        modelBuilder.Entity<Payment>(entity =>
        {
            entity.ToTable("Payments", "payments", table =>
                table.HasCheckConstraint("CK_Payments_PositiveAmount", "\"Amount\" > 0"));
            entity.HasKey(payment => payment.Id);
            entity.Property(payment => payment.Provider).HasMaxLength(80).IsRequired();
            entity.Property(payment => payment.IdempotencyKey).HasMaxLength(200).IsRequired();
            entity.Property(payment => payment.ProviderReference).HasMaxLength(200);
            entity.Property(payment => payment.Amount).HasPrecision(12, 2);
            entity.Property(payment => payment.Currency).HasMaxLength(3).IsRequired();
            entity.Property(payment => payment.Status).HasMaxLength(40).IsRequired();
            entity.Property(payment => payment.HostedPaymentUrl).HasMaxLength(2000);
            entity.HasIndex(payment => payment.IdempotencyKey).IsUnique();
            entity.HasIndex(payment => new { payment.Provider, payment.ProviderReference })
                .IsUnique().HasFilter("\"ProviderReference\" IS NOT NULL");
            entity.HasIndex(payment => new { payment.OrderId, payment.CreatedAt });
            entity.HasOne<Order>().WithMany().HasForeignKey(payment => payment.OrderId)
                .OnDelete(DeleteBehavior.Restrict);
        });
        modelBuilder.Entity<WebhookEvent>(entity =>
        {
            entity.ToTable("WebhookEvents", "payments");
            entity.HasKey(webhookEvent => webhookEvent.Id);
            entity.Property(webhookEvent => webhookEvent.Provider).HasMaxLength(80).IsRequired();
            entity.Property(webhookEvent => webhookEvent.ProviderEventId).HasMaxLength(200);
            entity.Property(webhookEvent => webhookEvent.PayloadHash).HasMaxLength(128).IsRequired();
            entity.Property(webhookEvent => webhookEvent.EventType).HasMaxLength(200).IsRequired();
            entity.Property(webhookEvent => webhookEvent.Payload).HasColumnType("jsonb").IsRequired();
            entity.Property(webhookEvent => webhookEvent.ProcessingError).HasMaxLength(1000);
            entity.HasIndex(webhookEvent => new { webhookEvent.Provider, webhookEvent.ProviderEventId })
                .IsUnique().HasFilter("\"ProviderEventId\" IS NOT NULL");
            entity.HasIndex(webhookEvent => new { webhookEvent.Provider, webhookEvent.PayloadHash })
                .IsUnique().HasFilter("\"ProviderEventId\" IS NULL");
            entity.HasIndex(webhookEvent => new { webhookEvent.ProcessedAt, webhookEvent.ReceivedAt });
        });
    }
}
