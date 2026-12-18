using System.Text.Json;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using ShopZa.Application.Identity;
using ShopZa.Contracts.Identity;
using ShopZa.Infrastructure.Persistence;

namespace ShopZa.Infrastructure.Identity;

public sealed class PasswordResetService(
    UserManager<ShopZaUser> users,
    ShopZaDbContext db,
    IDataProtectionProvider protection,
    ILogger<PasswordResetService> logger) : IPasswordResetService
{
    public const string MessageType = "Identity.CustomerPasswordResetRequested";
    public const string ProtectionPurpose = "ShopZa.PasswordResetOutbox.v1";

    public async Task RequestAsync(string email, CancellationToken cancellationToken)
    {
        var user = await users.FindByEmailAsync(email.Trim());
        if (user is null || !await IsEligibleAsync(users, user))
            return;

        var token = await users.GeneratePasswordResetTokenAsync(user);
        db.OutboxMessages.Add(new OutboxMessage
        {
            Type = MessageType,
            Payload = JsonSerializer.Serialize(new PasswordResetMessage(
                user.Id, protection.CreateProtector(ProtectionPurpose).Protect(token)))
        });
        await db.SaveChangesAsync(cancellationToken);
    }

    public async Task<PasswordResetResult> ResetAsync(ResetPasswordRequest request, CancellationToken cancellationToken)
    {
        if (request.UserId is null || request.UserId == Guid.Empty ||
            !EmailVerificationCode.TryDecodeIdentityToken(request.Token, out var token))
            return PasswordResetResult.InvalidLink;

        var user = await users.FindByIdAsync(request.UserId.Value.ToString());
        if (user is null || !await IsEligibleAsync(users, user) ||
            !await users.VerifyUserTokenAsync(user, users.Options.Tokens.PasswordResetTokenProvider, "ResetPassword", token))
            return PasswordResetResult.InvalidLink;

        foreach (var validator in users.PasswordValidators)
        {
            if (!(await validator.ValidateAsync(users, user, request.Password)).Succeeded)
                return PasswordResetResult.InvalidPassword;
        }

        var result = await users.ResetPasswordAsync(user, token, request.Password);
        if (!result.Succeeded)
            return PasswordResetResult.InvalidLink;

        logger.LogInformation("Customer password reset completed for user {UserId}", user.Id);
        return PasswordResetResult.Success;
    }

    public static async Task<bool> IsEligibleAsync(UserManager<ShopZaUser> users, ShopZaUser user)
    {
        if (!user.EmailConfirmed || user.Status != "Active" || user.TwoFactorEnabled)
            return false;
        var roles = await users.GetRolesAsync(user);
        return roles.Count == 1 && roles[0] == "Customer";
    }
}

public sealed record PasswordResetMessage(Guid UserId, string ProtectedToken);
