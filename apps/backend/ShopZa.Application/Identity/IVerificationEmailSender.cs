namespace ShopZa.Application.Identity;

public interface IVerificationEmailSender
{
    Task SendAsync(string email, string verificationCode, CancellationToken cancellationToken);
}
