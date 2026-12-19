namespace ShopZa.Application.Identity;

public interface IPasswordResetEmailSender
{
    Task SendAsync(string email, string link, CancellationToken cancellationToken);
}
