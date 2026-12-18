using ShopZa.Contracts.Identity;

namespace ShopZa.Application.Identity;

public interface IPasswordResetService
{
    Task RequestAsync(string email, CancellationToken cancellationToken);
    Task<PasswordResetResult> ResetAsync(ResetPasswordRequest request, CancellationToken cancellationToken);
}

public enum PasswordResetResult { Success, InvalidLink, InvalidPassword }
