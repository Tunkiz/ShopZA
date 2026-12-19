using ShopZa.Contracts.Identity;

namespace ShopZa.Application.Identity;

public interface IPasswordResetService
{
    Task RequestAsync(string email, CancellationToken cancellationToken);
    Task<PasswordResetResult> ResetAsync(ResetPasswordRequest request, CancellationToken cancellationToken);
    Task RequestVendorAsync(string email, CancellationToken cancellationToken);
    Task<PasswordResetResult> ResetVendorAsync(ResetPasswordRequest request, CancellationToken cancellationToken);
    Task<PasswordChangeResult> ChangeAsync(Guid userId, ChangePasswordRequest request);
}

public enum PasswordResetResult { Success, InvalidLink, InvalidPassword }
public enum PasswordChangeResult { Success, Forbidden, InvalidCurrentPassword, InvalidNewPassword, Conflict }
