namespace ShopZa.Application.Identity;

public interface ICustomerSessionService
{
    Task<bool> SignInAsync(string email, string password);
    Task RenewAfterPasswordChangeAsync(Guid userId);
    Task<bool> SignOutEverywhereAsync(Guid userId);
    Task SignOutAsync();
}
