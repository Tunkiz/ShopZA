namespace ShopZa.Api.Identity;

public interface IAdminInvitationEmailSender
{
    Task SendInvitationAsync(string email, string link, string role, CancellationToken cancellationToken);
    Task SendMfaRecoveryAsync(string email, string link, CancellationToken cancellationToken);
}
