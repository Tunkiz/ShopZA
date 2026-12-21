using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.AspNetCore.DataProtection.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using ShopZa.Infrastructure.Identity;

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
    public DbSet<EmailVerification> EmailVerifications => Set<EmailVerification>();
    public DbSet<VerificationRateLimit> VerificationRateLimits => Set<VerificationRateLimit>();
    public DbSet<VerificationResendCooldown> VerificationResendCooldowns => Set<VerificationResendCooldown>();
    public DbSet<VendorRoleRequest> VendorRoleRequests => Set<VendorRoleRequest>();
    public DbSet<Cart> Carts => Set<Cart>();
    public DbSet<CartItem> CartItems => Set<CartItem>();
    public DbSet<CatalogueProduct> CatalogueProducts => Set<CatalogueProduct>();
    public DbSet<Store> Stores => Set<Store>();
    public DbSet<InventoryItem> InventoryItems => Set<InventoryItem>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);
        modelBuilder.HasDefaultSchema("platform");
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
        modelBuilder.Entity<AdminMfaChallenge>(entity =>
        {
            entity.ToTable("AdminMfaChallenges", "identity");
            entity.HasKey(challenge => challenge.KeyHash);
            entity.Property(challenge => challenge.KeyHash).HasMaxLength(64);
            entity.Property(challenge => challenge.SecurityStamp).HasMaxLength(256).IsRequired();
            entity.HasIndex(challenge => challenge.ExpiresAt);
            entity.HasOne<ShopZaUser>().WithMany().HasForeignKey(challenge => challenge.UserId).OnDelete(DeleteBehavior.Cascade);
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
            entity.HasIndex(session => session.ExpiresAt);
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
            entity.HasIndex(item => new { item.CartId, item.ProductId, item.VariantId }).IsUnique();
            entity.HasOne(item => item.Cart).WithMany(cart => cart.Items).HasForeignKey(item => item.CartId).OnDelete(DeleteBehavior.Cascade);
        });
        modelBuilder.Entity<CatalogueProduct>(entity =>
        {
            entity.ToTable("Products", "catalogue");
            entity.HasKey(product => product.Id);
            entity.Property(product => product.Sku).HasMaxLength(100).IsRequired();
            entity.Property(product => product.Name).HasMaxLength(300).IsRequired();
            entity.Property(product => product.UnitPrice).HasPrecision(18, 2);
            entity.Property(product => product.VatRate).HasPrecision(9, 6);
            entity.Property(product => product.WeightKg).HasPrecision(12, 3);
            entity.Property(product => product.LengthCm).HasPrecision(12, 2);
            entity.Property(product => product.WidthCm).HasPrecision(12, 2);
            entity.Property(product => product.HeightCm).HasPrecision(12, 2);
        });
        modelBuilder.Entity<Store>(entity =>
        {
            entity.ToTable("Stores", "stores");
            entity.HasKey(store => store.Id);
            entity.Property(store => store.Name).HasMaxLength(200).IsRequired();
        });
        modelBuilder.Entity<InventoryItem>(entity =>
        {
            entity.ToTable("InventoryItems", "inventory", table =>
                table.HasCheckConstraint("CK_InventoryItems_Stock", "\"PhysicalQuantity\" >= 0 AND \"ReservedQuantity\" >= 0 AND \"PhysicalQuantity\" >= \"ReservedQuantity\""));
            entity.HasKey(item => item.Id);
            entity.HasIndex(item => new { item.ProductId, item.StoreId, item.VariantId }).IsUnique();
        });
    }
}
