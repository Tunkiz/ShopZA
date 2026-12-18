namespace ShopZa.Application.Identity;

public interface ICustomerSessionService
{
    Task<bool> SignInAsync(string email, string password);
    Task SignOutAsync();
}
