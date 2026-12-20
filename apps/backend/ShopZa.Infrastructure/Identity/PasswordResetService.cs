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
    public const string VendorMessageType = "Identity.VendorPasswordResetRequested";
    public const string VendorProtectionPurpose = "ShopZa.VendorPasswordResetOutbox.v1";

    public Task RequestAsync(string email, CancellationToken cancellationToken) => RequestAsync(email, false, cancellationToken);
    public Task RequestVendorAsync(string email, CancellationToken cancellationToken) => RequestAsync(email, true, cancellationToken);
    public Task<PasswordResetResult> ResetAsync(ResetPasswordRequest request, CancellationToken cancellationToken) =>
        ResetAsync(request, false, cancellationToken);
    public Task<PasswordResetResult> ResetVendorAsync(ResetPasswordRequest request, CancellationToken cancellationToken) =>
        ResetAsync(request, true, cancellationToken);

    public static async Task<bool> IsVendorEligibleAsync(UserManager<ShopZaUser> users, ShopZaUser user)
    {
        if (!user.EmailConfirmed || user.Status != "Active" || user.TwoFactorEnabled ||
            !await users.HasPasswordAsync(user))
            return false;
        var roles = await users.GetRolesAsync(user);
        return (roles.Contains("Vendor") || roles.Contains("VendorStaff") || roles.Contains("VendorApplicant")) &&
            roles.All(role => role is "Customer" or "Vendor" or "VendorStaff" or "VendorApplicant");
    }

    private async Task RequestAsync(string email, bool vendor, CancellationToken cancellationToken)
    {
        var user = await users.FindByEmailAsync(email.Trim());
        if (user is null || !(vendor ? await IsVendorEligibleAsync(users, user) :
            await CustomerEligibility.IsEligibleAsync(users, user)))
            return;

        var token = await users.GeneratePasswordResetTokenAsync(user);
        db.OutboxMessages.Add(new OutboxMessage
        {
            Type = vendor ? VendorMessageType : MessageType,
            Payload = JsonSerializer.Serialize(new PasswordResetMessage(
                user.Id, protection.CreateProtector(vendor ? VendorProtectionPurpose : ProtectionPurpose).Protect(token)))
        });
        await db.SaveChangesAsync(cancellationToken);
    }

    private async Task<PasswordResetResult> ResetAsync(ResetPasswordRequest request, bool vendor, CancellationToken cancellationToken)
    {
        if (request.UserId is null || request.UserId == Guid.Empty ||
            !EmailVerificationCode.TryDecodeIdentityToken(request.Token, out var token))
            return PasswordResetResult.InvalidLink;

        var user = await users.FindByIdAsync(request.UserId.Value.ToString());
        if (user is null || !(vendor ? await IsVendorEligibleAsync(users, user) :
            await CustomerEligibility.IsEligibleAsync(users, user)) ||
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

        logger.LogInformation("{Portal} password reset completed for user {UserId}", vendor ? "Vendor" : "Customer", user.Id);
        return PasswordResetResult.Success;
    }

    public async Task<PasswordChangeResult> ChangeAsync(Guid userId, ChangePasswordRequest request)
    {
        var user = await users.FindByIdAsync(userId.ToString());
        if (user is null || !await CustomerEligibility.IsEligibleAsync(users, user))
            return PasswordChangeResult.Forbidden;
        if (!await users.CheckPasswordAsync(user, request.CurrentPassword))
            return PasswordChangeResult.InvalidCurrentPassword;
        foreach (var validator in users.PasswordValidators)
        {
            if (!(await validator.ValidateAsync(users, user, request.NewPassword)).Succeeded)
                return PasswordChangeResult.InvalidNewPassword;
        }
        var result = await users.ChangePasswordAsync(user, request.CurrentPassword, request.NewPassword);
        if (!result.Succeeded)
        {
            if (result.Errors.Any() && result.Errors.All(error => error.Code == "PasswordMismatch"))
                return PasswordChangeResult.InvalidCurrentPassword;
            if (result.Errors.Any() && result.Errors.All(error => error.Code == "ConcurrencyFailure"))
                return PasswordChangeResult.Conflict;
            throw new InvalidOperationException("The customer password could not be changed.");
        }
        logger.LogInformation("Customer password changed for user {UserId}", userId);
        return PasswordChangeResult.Success;
    }
}

public sealed record PasswordResetMessage(Guid UserId, string ProtectedToken);
