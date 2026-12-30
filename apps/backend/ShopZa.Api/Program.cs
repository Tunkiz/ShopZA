using Asp.Versioning;
using System.Security.Cryptography.X509Certificates;
using System.Threading.RateLimiting;
using System.Net;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using ShopZa.Api;
using ShopZa.Api.Controllers;
using ShopZa.Api.Inventory;
using ShopZa.Api.Identity;
using ShopZa.Application.Catalogue;
using ShopZa.Application.Deliveries;
using ShopZa.Application.Discovery;
using ShopZa.Application.Identity;
using ShopZa.Application.Inventory;
using ShopZa.Application.Orders;
using ShopZa.Application.Shopping;
using ShopZa.Application.Vendors;
using ShopZa.Infrastructure.Catalogue;
using ShopZa.Infrastructure.Deliveries;
using ShopZa.Infrastructure.Discovery;
using ShopZa.Infrastructure.Identity;
using ShopZa.Infrastructure.Inventory;
using ShopZa.Infrastructure.Orders;
using ShopZa.Infrastructure.Persistence;
using ShopZa.Infrastructure.Shopping;
using ShopZa.Infrastructure.Uploads;
using ShopZa.Infrastructure.Vendors;

var bootstrapCommand = args.Length > 0 && args[0] == "bootstrap-admin";
var migrateUploadsCommand = args.Length > 0 && args[0] == "migrate-uploads";
if (bootstrapCommand && (args.Length != 1 || Console.IsInputRedirected || Console.IsOutputRedirected))
{
    Console.Error.WriteLine("Administrator setup requires an interactive terminal and no additional arguments.");
    Environment.ExitCode = 1;
    return;
}
if (migrateUploadsCommand && args.Length != 1)
{
    Console.Error.WriteLine("The migrate-uploads command takes no additional arguments.");
    Environment.ExitCode = 1;
    return;
}

var builder = WebApplication.CreateBuilder(args);
var reservationLifetimeMinutes = builder.Configuration.GetValue<int?>("Inventory:ReservationLifetimeMinutes");
if (reservationLifetimeMinutes is null or <= 0)
    throw new InvalidOperationException("Inventory:ReservationLifetimeMinutes must be positive.");
builder.Services.AddSingleton(new StockReservationPolicy(TimeSpan.FromMinutes(reservationLifetimeMinutes.Value)));
var standardVatRatePercent = builder.Configuration.GetValue<decimal?>("Tax:StandardVatRatePercent");
if (standardVatRatePercent is null or <= 0 or > 100)
    throw new InvalidOperationException("Tax:StandardVatRatePercent must be greater than 0 and no more than 100.");
builder.Services.AddSingleton(new CheckoutVatPolicy(standardVatRatePercent.Value));
builder.Services.AddSingleton(services =>
    VendorMfaSettings.FromConfiguration(services.GetRequiredService<IConfiguration>()));
builder.Services.AddSingleton(services =>
    VendorRegistrationSettings.FromConfiguration(services.GetRequiredService<IConfiguration>(),
        services.GetRequiredService<IHostEnvironment>()));
builder.Services.AddSingleton(services =>
    AdminAuthenticationSettings.FromConfiguration(services.GetRequiredService<IConfiguration>()));
builder.Services.AddSingleton(services =>
    AdminInvitationSettings.FromConfiguration(services.GetRequiredService<IConfiguration>(),
        services.GetRequiredService<IHostEnvironment>()));
builder.Services.AddSingleton(services =>
    VendorAuthenticationSettings.FromConfiguration(services.GetRequiredService<IConfiguration>()));
builder.Services.AddSingleton(services =>
    VendorPasswordResetSettings.FromConfiguration(services.GetRequiredService<IConfiguration>(),
        services.GetRequiredService<IHostEnvironment>()));
builder.Services.AddSingleton(services => new VendorOnboardingPolicy(
    services.GetRequiredService<IConfiguration>()["VendorOnboarding:AgreementVersion"]));

builder.Services.AddControllersWithViews();
// Behind the reverse proxy the real client address and scheme arrive in X-Forwarded-* headers.
// They are trusted only from the networks listed in ReverseProxy:TrustedNetworks (CIDR, for example
// "172.18.0.0/16" for the Docker network). With no setting, the headers are ignored, which is the safe default.
var trustedProxyNetworks = builder.Configuration.GetSection("ReverseProxy:TrustedNetworks").Get<string[]>() ?? [];
if (trustedProxyNetworks.Length > 0)
{
    builder.Services.Configure<ForwardedHeadersOptions>(options =>
    {
        options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
        options.ForwardLimit = 1;
        options.KnownProxies.Clear();
        options.KnownIPNetworks.Clear();
        foreach (var network in trustedProxyNetworks)
        {
            options.KnownIPNetworks.Add(System.Net.IPNetwork.Parse(network));
        }
    });
}
builder.Services.AddOpenApi();
builder.Services.AddApiVersioning(options =>
{
    options.DefaultApiVersion = new ApiVersion(1, 0);
    options.AssumeDefaultVersionWhenUnspecified = true;
    options.ReportApiVersions = true;
}).AddMvc().AddApiExplorer(options =>
{
    options.GroupNameFormat = "'v'VVV";
    options.SubstituteApiVersionInUrl = true;
});

builder.Services.AddProblemDetails();
builder.Services.AddAuthorizationBuilder()
    .AddPolicy(VendorAuthenticationService.Policy, policy => policy
        .RequireAuthenticatedUser().RequireRole("Vendor", "VendorStaff"))
    .AddPolicy(VendorAuthenticationService.PortalPolicy, policy => policy
        .RequireAuthenticatedUser().RequireRole("Vendor", "VendorStaff", "VendorApplicant"))
    .AddPolicy(AdminAuthorizationPolicies.AdminAccess, policy => policy
        .RequireAuthenticatedUser()
        .RequireAssertion(context => AdminAuthorizationPolicies.HasMfaRole(
            context.User, "Administrator", "SuperAdministrator")))
    .AddPolicy(AdminAuthorizationPolicies.SuperAdminAccess, policy => policy
        .RequireAuthenticatedUser()
        .RequireAssertion(context => AdminAuthorizationPolicies.HasMfaRole(context.User, "SuperAdministrator")));
builder.Services.AddAntiforgery(options =>
{
    options.HeaderName = "X-CSRF-TOKEN";
    options.Cookie.Name = "__Host-ShopZa.Antiforgery";
    options.Cookie.SecurePolicy = CookieSecurePolicy.Always;
    options.Cookie.SameSite = SameSiteMode.Strict;
});
builder.Services.AddRateLimiter(options =>
{
    options.AddPolicy("authentication", context =>
        RateLimitPartition.GetFixedWindowLimiter(
            context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
            _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = 30,
                Window = TimeSpan.FromMinutes(1),
                QueueLimit = 0
            }));
    options.AddPolicy("admin-authentication", context =>
    {
        var settings = context.RequestServices.GetRequiredService<AdminAuthenticationSettings>();
        if (!settings.Enabled)
            return RateLimitPartition.GetNoLimiter(context.Connection.RemoteIpAddress?.ToString() ?? "unknown");
        return RateLimitPartition.GetFixedWindowLimiter(
            context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
            _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = settings.RequestsPerMinute,
                Window = TimeSpan.FromMinutes(1),
                QueueLimit = 0
            });
    });
    options.OnRejected = async (context, cancellationToken) =>
    {
        context.HttpContext.Response.StatusCode = StatusCodes.Status429TooManyRequests;
        context.HttpContext.Response.Headers.RetryAfter = "60";
        await context.HttpContext.Response.WriteAsJsonAsync(
            new ProblemDetails { Status = 429, Title = "Too many requests" },
            options: null,
            contentType: "application/problem+json",
            cancellationToken: cancellationToken);
    };
});
builder.Services.AddSingleton<AccountRateLimiter>();

var healthChecks = builder.Services.AddHealthChecks()
    .AddCheck("self", () => HealthCheckResult.Healthy(), tags: ["live"]);
builder.Services.AddDbContext<ShopZaDbContext>((services, options) =>
{
    options.UseNpgsql(GetConnectionString(services));
});
builder.Services.AddAuthentication(options =>
    {
        options.DefaultScheme = IdentityConstants.ApplicationScheme;
        options.DefaultAuthenticateScheme = "ShopZa.Portal";
        options.DefaultChallengeScheme = "ShopZa.Portal";
        options.DefaultForbidScheme = "ShopZa.Portal";
    })
    .AddPolicyScheme("ShopZa.Portal", null, options =>
        options.ForwardDefaultSelector = context => context.Request.Path.StartsWithSegments("/api/v1/admin")
            ? AdminAuthenticationService.SessionScheme
            : context.Request.Path.StartsWithSegments("/api/v1/vendors")
                ? VendorAuthenticationService.SessionScheme
                : IdentityConstants.ApplicationScheme)
    .AddCookie(IdentityConstants.ApplicationScheme, options =>
    {
        ConfigureCustomerCookie(options);
        options.CookieManager = new SessionCookieManager(issuance: false);
        options.Events.OnValidatePrincipal = SecurityStampValidator.ValidatePrincipalAsync;
        options.Events.OnRedirectToLogin = context => Results.Problem(
            statusCode: StatusCodes.Status401Unauthorized, title: "Authentication required")
            .ExecuteAsync(context.HttpContext);
        options.Events.OnRedirectToAccessDenied = context => Results.Problem(
            statusCode: StatusCodes.Status403Forbidden, title: "Access denied")
            .ExecuteAsync(context.HttpContext);
    })
    .AddCookie(CustomerSessionService.IssuanceScheme, options =>
    {
        ConfigureCustomerCookie(options);
        options.CookieManager = new SessionCookieManager(issuance: true);
    })
    .AddCookie(AdminAuthenticationService.SessionScheme, options =>
    {
        ConfigureAdminCookie(options);
        options.CookieManager = new SessionCookieManager(issuance: false);
        options.Events.OnValidatePrincipal = AdminSessionValidator.ValidateAsync;
        options.Events.OnRedirectToLogin = context => Results.Problem(
            statusCode: StatusCodes.Status401Unauthorized, title: "Authentication required")
            .ExecuteAsync(context.HttpContext);
        options.Events.OnRedirectToAccessDenied = context => Results.Problem(
            statusCode: StatusCodes.Status403Forbidden, title: "Access denied")
            .ExecuteAsync(context.HttpContext);
    })
    .AddCookie(AdminAuthenticationService.IssuanceScheme, options =>
    {
        ConfigureAdminCookie(options);
        options.CookieManager = new SessionCookieManager(issuance: true);
    })
    .AddCookie(VendorAuthenticationService.SessionScheme, options =>
    {
        ConfigureVendorCookie(options);
        options.CookieManager = new SessionCookieManager(issuance: false);
        options.Events.OnValidatePrincipal = VendorAuthenticationService.ValidateAsync;
        options.Events.OnRedirectToLogin = context => Results.Problem(
            statusCode: StatusCodes.Status401Unauthorized, title: "Authentication required")
            .ExecuteAsync(context.HttpContext);
        options.Events.OnRedirectToAccessDenied = context => Results.Problem(
            statusCode: StatusCodes.Status403Forbidden, title: "Access denied")
            .ExecuteAsync(context.HttpContext);
    })
    .AddCookie(VendorAuthenticationService.IssuanceScheme, options =>
    {
        ConfigureVendorCookie(options);
        options.CookieManager = new SessionCookieManager(issuance: true);
    })
    .AddCookie(IdentityConstants.TwoFactorRememberMeScheme, options =>
    {
        options.Cookie.Name = "__Host-ShopZa.TwoFactorRememberMe";
        options.Cookie.Path = "/";
        options.Cookie.HttpOnly = true;
        options.Cookie.SecurePolicy = CookieSecurePolicy.Always;
        options.Cookie.SameSite = SameSiteMode.Strict;
    });
builder.Services.AddSingleton<CustomerTicketStore>();
builder.Services.AddSingleton<AdminTicketStore>();
builder.Services.AddSingleton<VendorTicketStore>();
builder.Services.AddOptions<CookieAuthenticationOptions>(IdentityConstants.ApplicationScheme)
    .Configure<CustomerTicketStore>((options, store) => options.SessionStore = store);
builder.Services.AddOptions<CookieAuthenticationOptions>(CustomerSessionService.IssuanceScheme)
    .Configure<CustomerTicketStore, IDataProtectionProvider>((options, store, protection) =>
    {
        options.SessionStore = store;
        // Match the framework's application-cookie protector so issued cookies remain interoperable.
        options.TicketDataFormat = new TicketDataFormat(protection.CreateProtector(
            "Microsoft.AspNetCore.Authentication.Cookies.CookieAuthenticationMiddleware",
            IdentityConstants.ApplicationScheme, "v2"));
    });
builder.Services.AddOptions<CookieAuthenticationOptions>(AdminAuthenticationService.SessionScheme)
    .Configure<AdminTicketStore, AdminAuthenticationSettings>((options, store, settings) =>
    {
        options.SessionStore = store;
        options.ExpireTimeSpan = TimeSpan.FromMinutes(settings.Enabled ? settings.IdleMinutes : 1);
    });
builder.Services.AddOptions<CookieAuthenticationOptions>(AdminAuthenticationService.IssuanceScheme)
    .Configure<AdminTicketStore, IDataProtectionProvider, AdminAuthenticationSettings>((options, store, protection, settings) =>
    {
        options.SessionStore = store;
        options.ExpireTimeSpan = TimeSpan.FromMinutes(settings.Enabled ? settings.IdleMinutes : 1);
        options.TicketDataFormat = new TicketDataFormat(protection.CreateProtector(
            "Microsoft.AspNetCore.Authentication.Cookies.CookieAuthenticationMiddleware",
            AdminAuthenticationService.SessionScheme, "v2"));
    });
builder.Services.AddOptions<CookieAuthenticationOptions>(VendorAuthenticationService.SessionScheme)
    .Configure<VendorTicketStore>((options, store) => options.SessionStore = store);
builder.Services.AddOptions<CookieAuthenticationOptions>(VendorAuthenticationService.IssuanceScheme)
    .Configure<VendorTicketStore, IDataProtectionProvider>((options, store, protection) =>
    {
        options.SessionStore = store;
        options.TicketDataFormat = new TicketDataFormat(protection.CreateProtector(
            "Microsoft.AspNetCore.Authentication.Cookies.CookieAuthenticationMiddleware",
            VendorAuthenticationService.SessionScheme, "v2"));
    });
builder.Services.AddHostedService<ExpiredSessionCleanupWorker>();
builder.Services.AddIdentityCore<ShopZaUser>(options =>
{
    options.User.RequireUniqueEmail = true;
    options.Password.RequiredLength = 8;
    options.SignIn.RequireConfirmedEmail = true;
    options.Tokens.PasswordResetTokenProvider = "CustomerPasswordReset";
})
    .AddRoles<IdentityRole<Guid>>()
    .AddEntityFrameworkStores<ShopZaDbContext>()
    .AddUserStore<ProtectedAuthenticatorUserStore>()
    .AddSignInManager()
    .AddDefaultTokenProviders()
    .AddTokenProvider<PasswordResetTokenProvider>("CustomerPasswordReset")
    .AddTokenProvider<VendorRegistrationTokenProvider>(VendorRegistrationService.TokenProvider);
var resetSettings = PasswordResetSettings.FromConfiguration(builder.Configuration, builder.Environment);
builder.Services.AddSingleton(resetSettings);
builder.Services.Configure<PasswordResetTokenOptions>(options =>
{
    options.Name = "ShopZa.CustomerPasswordReset";
    options.TokenLifespan = TimeSpan.FromMinutes(resetSettings.TokenLifetimeMinutes);
});
builder.Services.AddOptions<VendorRegistrationTokenOptions>().Configure<VendorRegistrationSettings>((options, settings) =>
{
    options.Name = "ShopZa.VendorRegistrationEmail";
    if (settings.Policy is { } policy)
        options.TokenLifespan = TimeSpan.FromMinutes(policy.VerificationLifetimeMinutes);
});
builder.Services.Configure<SecurityStampValidatorOptions>(options =>
{
    options.ValidationInterval = TimeSpan.Zero;
    options.OnRefreshingPrincipal = context =>
    {
        if (context.NewPrincipal is null)
            throw new InvalidOperationException("The refreshed customer principal is missing.");
        CustomerClaims.RestrictRoles(context.NewPrincipal);
        return Task.CompletedTask;
    };
});
var dataProtection = builder.Services.AddDataProtection()
    .SetApplicationName("ShopZA")
    .PersistKeysToDbContext<ShopZaDbContext>();
if (!builder.Environment.IsDevelopment())
{
    _ = SmtpVerificationEmailSender.GetSettings(builder.Configuration, builder.Environment);
    var certificatePath = builder.Configuration["DataProtection:CertificatePath"];
    if (string.IsNullOrWhiteSpace(certificatePath))
        throw new InvalidOperationException("DataProtection:CertificatePath is required outside development.");
    var certificate = X509CertificateLoader.LoadPkcs12FromFile(
        certificatePath, builder.Configuration["DataProtection:CertificatePassword"]);
    if (!certificate.HasPrivateKey)
        throw new InvalidOperationException("The data protection certificate must include its private key.");
    dataProtection.ProtectKeysWithCertificate(certificate);
}
builder.Services.AddScoped<IRegistrationService, RegistrationService>();
builder.Services.AddScoped<ICartService, CartService>();
builder.Services.AddSingleton<TimeProvider>(TimeProvider.System);
builder.Services.AddScoped<ICheckoutService, CheckoutService>();
builder.Services.AddScoped<IDeliveryQuoteProvider, StubDeliveryQuoteProvider>();
builder.Services.AddScoped<IStockReservationService, StockReservationService>();
builder.Services.AddScoped<IVendorRegistrationService, VendorRegistrationService>();
builder.Services.AddScoped<IVendorOnboardingIdentity, VendorOnboardingIdentity>();
builder.Services.AddScoped<IVendorOnboardingService, VendorOnboardingService>();
builder.Services.AddSingleton<IUploadScanner, ClamAvUploadScanner>();
builder.Services.AddSingleton<IImageProcessor, SkiaSharpImageProcessor>();
builder.Services.AddSingleton<IFileStore, LocalFileStore>();
builder.Services.AddSingleton<UploadContentProcessor>();
builder.Services.AddScoped<LegacyUploadMigration>();
builder.Services.AddScoped<UploadRateLimiter>();
builder.Services.AddScoped<PendingUploadQueue>();
builder.Services.AddScoped<PendingUploadProcessor>();
builder.Services.AddScoped<PendingUploadCleanup>();
builder.Services.AddSingleton<QuarantineStorage>();
builder.Services.AddHostedService<ShopZa.Api.Uploads.PendingUploadWorker>();
builder.Services.AddScoped<ShopZa.Api.Filters.UploadRateLimitFilter>();
builder.Services.AddSingleton<VendorDocumentStorage>();
builder.Services.AddScoped<ICatalogueService, CatalogueService>();
builder.Services.AddScoped<IVendorOrderService, VendorOrderService>();
builder.Services.AddScoped<IAdminOrderService, AdminOrderService>();
builder.Services.AddScoped<IDeliveryStatusService, DeliveryStatusService>();
builder.Services.AddScoped<IDiscoveryService, DiscoveryService>();
builder.Services.AddSingleton<ProductImageStorage>();
builder.Services.AddScoped<IAdminBootstrapService, AdminBootstrapService>();
builder.Services.AddScoped<IAdminUserManagementService, AdminUserManagementService>();
builder.Services.AddScoped<AdminAuthenticationService>();
builder.Services.AddScoped<AdminInvitationService>();
builder.Services.AddScoped<VendorAuthenticationService>();
builder.Services.AddScoped<VendorMfaService>();
builder.Services.AddSingleton<NumericVerificationCodes>();
builder.Services.AddScoped<VerificationGuessLimiter>();
builder.Services.AddScoped<VerificationResendLimiter>();
builder.Services.AddScoped<ICustomerSessionService, CustomerSessionService>();
builder.Services.AddScoped<CustomerSessionManagement>();
builder.Services.AddScoped<ICustomerProfileService, CustomerProfileService>();
builder.Services.AddScoped<IPasswordResetService, PasswordResetService>();
builder.Services.AddScoped<IVendorRoleRequestService, VendorRoleRequestService>();
builder.Services.AddScoped<IVerificationEmailSender, SmtpVerificationEmailSender>();
builder.Services.AddScoped<IPasswordResetEmailSender, SmtpVerificationEmailSender>();
builder.Services.AddScoped<IVendorRegistrationEmailSender, SmtpVerificationEmailSender>();
builder.Services.AddScoped<IAdminInvitationEmailSender, SmtpVerificationEmailSender>();
builder.Services.AddHostedService<VerificationOutboxWorker>();
builder.Services.AddHostedService<PasswordResetOutboxWorker>();
builder.Services.AddHostedService<VendorRegistrationOutboxWorker>();
builder.Services.AddHostedService<AdminInvitationOutboxWorker>();
builder.Services.AddHostedService<StockReservationExpiryWorker>();
healthChecks.AddCheck<PostgresHealthCheck>("postgres", tags: ["ready"]);

static string GetConnectionString(IServiceProvider services)
{
    var connectionString = services.GetRequiredService<IConfiguration>().GetConnectionString("ShopZa");
    return !string.IsNullOrWhiteSpace(connectionString)
        ? connectionString
        : throw new InvalidOperationException("Connection string 'ShopZa' is not configured.");
}

static void ConfigureCustomerCookie(CookieAuthenticationOptions options)
{
    options.Cookie.Name = "__Host-ShopZa.Session";
    options.Cookie.Path = "/";
    options.Cookie.HttpOnly = true;
    options.Cookie.SecurePolicy = CookieSecurePolicy.Always;
    options.Cookie.SameSite = SameSiteMode.Strict;
}

static void ConfigureAdminCookie(CookieAuthenticationOptions options)
{
    options.Cookie.Name = "__Host-ShopZa.AdminSession";
    options.Cookie.Path = "/";
    options.Cookie.HttpOnly = true;
    options.Cookie.SecurePolicy = CookieSecurePolicy.Always;
    options.Cookie.SameSite = SameSiteMode.Strict;
    options.SlidingExpiration = true;
}

static void ConfigureVendorCookie(CookieAuthenticationOptions options)
{
    options.Cookie.Name = "__Host-ShopZa.VendorSession";
    options.Cookie.Path = "/";
    options.Cookie.HttpOnly = true;
    options.Cookie.SecurePolicy = CookieSecurePolicy.Always;
    options.Cookie.SameSite = SameSiteMode.Strict;
}

var app = builder.Build();
_ = app.Services.GetRequiredService<NumericVerificationCodes>();
_ = app.Services.GetRequiredService<AdminAuthenticationSettings>();
_ = app.Services.GetRequiredService<AdminInvitationSettings>();
_ = app.Services.GetRequiredService<VendorAuthenticationSettings>();
_ = app.Services.GetRequiredService<VendorPasswordResetSettings>();
_ = app.Services.GetRequiredService<VendorRegistrationSettings>();
_ = app.Services.GetRequiredService<VendorMfaSettings>();

if (app.Configuration.GetValue<bool>("Database:ApplyMigrationsOnStartup"))
{
    await using var scope = app.Services.CreateAsyncScope();
    var dbContext = scope.ServiceProvider.GetRequiredService<ShopZaDbContext>();
    await dbContext.Database.MigrateAsync();
}

if (bootstrapCommand)
{
    try
    {
        await AdminBootstrapCommand.RunAsync(app.Services, CancellationToken.None);
    }
    catch (InvalidOperationException exception)
    {
        Console.Error.WriteLine(exception.Message);
        Environment.ExitCode = 1;
    }
    return;
}

if (migrateUploadsCommand)
{
    await using var scope = app.Services.CreateAsyncScope();
    var unresolved = await scope.ServiceProvider.GetRequiredService<LegacyUploadMigration>()
        .RunAsync(CancellationToken.None);
    if (unresolved > 0)
    {
        Console.Error.WriteLine($"Upload migration finished with {unresolved} unresolved files.");
        Environment.ExitCode = 1;
    }
    return;
}

if (trustedProxyNetworks.Length > 0)
{
    app.UseForwardedHeaders();
}

app.UseExceptionHandler();
app.UseStatusCodePages();
app.UseRateLimiter();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

app.UseHttpsRedirection();
app.UseAuthentication();
app.UseAuthorization();

app.MapControllers();
app.MapHealthChecks("/health", new HealthCheckOptions
{
    Predicate = check => check.Tags.Contains("ready")
}).AllowAnonymous();
app.MapHealthChecks("/health/live", new HealthCheckOptions
{
    Predicate = check => check.Tags.Contains("live")
}).AllowAnonymous();
app.MapGet("/api/v1/version", () => new
{
    name = "ShopZA",
    version = typeof(Program).Assembly.GetName().Version?.ToString() ?? "1.0.0",
    apiVersion = "1"
}).AllowAnonymous();

app.Run();

public partial class Program { }
