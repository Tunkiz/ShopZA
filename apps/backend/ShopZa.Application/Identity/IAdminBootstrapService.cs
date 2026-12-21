namespace ShopZa.Application.Identity;

public sealed record AdminBootstrapRequest(string Email, string FirstName, string LastName, string Password);

public interface IAdminBootstrapService
{
    Task<string[]> CreateAsync(AdminBootstrapRequest request, string oneTimeSecret,
        Func<string, Task<string>> readAuthenticatorCode, CancellationToken cancellationToken);
}
