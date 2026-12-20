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
    public DbSet<AdminInvitation> AdminInvitations => Set<AdminInvitation>();
    public DbSet<AdminMfaRecoveryCode> AdminMfaRecoveryCodes => Set<AdminMfaRecoveryCode>();
    public DbSet<EmailVerification> EmailVerifications => Set<EmailVerification>();
    public DbSet<VerificationRateLimit> VerificationRateLimits => Set<VerificationRateLimit>();
    public DbSet<VerificationResendCooldown> VerificationResendCooldowns => Set<VerificationResendCooldown>();
    public DbSet<VendorRoleRequest> VendorRoleRequests => Set<VendorRoleRequest>();
    public DbSet<VendorRegistration> VendorRegistrations => Set<VendorRegistration>();
    public DbSet<VendorMfaState> VendorMfaStates => Set<VendorMfaState>();
    public DbSet<VendorMfaChallenge> VendorMfaChallenges => Set<VendorMfaChallenge>();
    public DbSet<VendorMfaRecoveryCode> VendorMfaRecoveryCodes => Set<VendorMfaRecoveryCode>();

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
            }, new IdentityRole<Guid>
            {
                Id = Guid.Parse("019b3f00-0000-7000-8000-000000000009"),
                Name = "VendorStaff",
                NormalizedName = "VENDORSTAFF",
                ConcurrencyStamp = "019b3f00-0000-7000-8000-00000000000a"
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
        modelBuilder.Entity<OutboxMessage>(entity =>
        {
            entity.ToTable("OutboxMessages", "platform");
            entity.Property(message => message.Type).HasMaxLength(100).IsRequired();
            entity.Property(message => message.Payload).HasColumnType("jsonb").IsRequired();
            entity.HasIndex(message => message.CreatedAt)
                .HasFilter("\"ProcessedAt\" IS NULL");
        });
    }
}
