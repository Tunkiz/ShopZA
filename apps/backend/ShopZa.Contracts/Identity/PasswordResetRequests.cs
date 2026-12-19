using System.ComponentModel.DataAnnotations;

namespace ShopZa.Contracts.Identity;

public sealed record ChangePasswordRequest(
    [Required, StringLength(128, MinimumLength = 1)] string CurrentPassword,
    [Required, StringLength(128, MinimumLength = 1)] string NewPassword);

public sealed record ForgotPasswordRequest(
    [Required, EmailAddress, StringLength(256)] string Email);

public sealed record ResetPasswordRequest(
    [Required] Guid? UserId,
    [Required, StringLength(2000, MinimumLength = 1)] string Token,
    [Required, StringLength(128, MinimumLength = 8)] string Password);
