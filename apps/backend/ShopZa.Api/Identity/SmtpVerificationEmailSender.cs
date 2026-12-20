using System.Net;
using System.Net.Mail;
using ShopZa.Application.Identity;

namespace ShopZa.Api.Identity;

public sealed class SmtpVerificationEmailSender(IConfiguration configuration, IHostEnvironment environment)
    : IVerificationEmailSender, IPasswordResetEmailSender, IVendorRegistrationEmailSender, IAdminInvitationEmailSender
{
    public Task SendAsync(string email, string verificationCode, CancellationToken cancellationToken) =>
        SendMessageAsync(email, "Verify your ShopZA email",
            $"Use this verification code to verify your ShopZA email address:\n\nVerification code: {verificationCode}\n\nIf you did not request this, you can ignore this email.",
            cancellationToken);

    Task IPasswordResetEmailSender.SendAsync(string email, string link, CancellationToken cancellationToken) =>
        SendMessageAsync(email, "Reset your ShopZA password",
            $"We received a request to reset the password for your account. This link works for a limited time and only once:\n\n{link}\n\nIf you did not request this, ignore this email. We will never ask for your password by email.",
            cancellationToken);

    Task IVendorRegistrationEmailSender.SendAsync(string email, string link, CancellationToken cancellationToken) =>
        SendMessageAsync(email, "Confirm your ShopZA vendor email",
            $"Confirm your email to request a vendor account:\n\n{link}\n\nIf you did not request this, ignore this email.",
            cancellationToken);

    Task IAdminInvitationEmailSender.SendInvitationAsync(string email, string link, string role,
        CancellationToken cancellationToken) =>
        SendMessageAsync(email, "Invitation to ShopZA administration",
            $"A SuperAdministrator invited you to ShopZA as {role}.\n\nUse this one-time link within the configured invitation period to choose your password and set up two-step sign-in:\n\n{link}\n\nIf you were not expecting this invitation, ignore this email.",
            cancellationToken);

    Task IAdminInvitationEmailSender.SendMfaRecoveryAsync(string email, string link,
        CancellationToken cancellationToken) =>
        SendMessageAsync(email, "ShopZA administrator sign-in recovery",
            $"A SuperAdministrator requested a reset of your administrator authenticator. Your administrator access is temporarily disabled.\n\nUse this one-time link within the configured recovery period, confirm your current password, and set up a new authenticator:\n\n{link}\n\nIf you did not request this, contact another ShopZA SuperAdministrator.",
            cancellationToken);

    private async Task SendMessageAsync(string email, string subject, string body, CancellationToken cancellationToken)
    {
        var (host, from, port, enableSsl, username, password) = GetSettings(configuration, environment);
        using var message = new MailMessage(from, email)
        {
            Subject = subject,
            Body = body
        };
        using var client = new SmtpClient(host, port)
        {
            EnableSsl = enableSsl,
            Timeout = 15000
        };
        if (!string.IsNullOrEmpty(username))
            client.Credentials = new NetworkCredential(username, password);

        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(TimeSpan.FromSeconds(15));
        try
        {
            await client.SendMailAsync(message, timeout.Token);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            throw new SmtpException("SMTP delivery timed out.");
        }
    }

    public static (string Host, string From, int Port, bool EnableSsl, string? Username, string? Password)
        GetSettings(IConfiguration configuration, IHostEnvironment environment)
    {
        var host = configuration["Email:Smtp:Host"];
        var from = configuration["Email:Smtp:From"];
        var port = configuration.GetValue<int?>("Email:Smtp:Port");
        var enableSsl = configuration.GetValue<bool>("Email:Smtp:EnableSsl");
        if (string.IsNullOrWhiteSpace(host) || string.IsNullOrWhiteSpace(from) ||
            !MailAddress.TryCreate(from, out _) ||
            port is null or < 1 or > 65535 || (!environment.IsDevelopment() && !enableSsl))
        {
            throw new InvalidOperationException("SMTP delivery is not configured securely.");
        }
        var username = configuration["Email:Smtp:Username"];
        var password = configuration["Email:Smtp:Password"];
        if (string.IsNullOrEmpty(username) != string.IsNullOrEmpty(password))
            throw new InvalidOperationException("SMTP credentials are incomplete.");
        return (host, from, port.Value, enableSsl, username, password);
    }
}
