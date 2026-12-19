namespace ShopZa.Application.Identity;

public interface IVendorRegistrationEmailSender
{
    Task SendAsync(string email, string link, CancellationToken cancellationToken);
}
