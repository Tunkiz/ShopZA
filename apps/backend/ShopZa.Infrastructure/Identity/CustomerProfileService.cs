using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using ShopZa.Application.Identity;
using ShopZa.Contracts.Identity;
using ShopZa.Infrastructure.Persistence;

namespace ShopZa.Infrastructure.Identity;

public sealed class CustomerProfileService(ShopZaDbContext db, ILogger<CustomerProfileService> logger) : ICustomerProfileService
{
    private IQueryable<ShopZaUser> Eligible(Guid userId) =>
        from user in db.Users
        where user.Id == userId && user.Status == "Active" && user.EmailConfirmed && user.Email != null &&
              (from membership in db.UserRoles
               join role in db.Roles on membership.RoleId equals role.Id
               where membership.UserId == user.Id && role.NormalizedName == "CUSTOMER"
               select membership.UserId).Any()
        select user;

    public Task<CustomerProfile?> GetAsync(Guid userId, CancellationToken cancellationToken) =>
        Eligible(userId).AsNoTracking()
            .Select(user => new CustomerProfile(user.FirstName, user.LastName, user.Email!, user.PhoneNumber))
            .SingleOrDefaultAsync(cancellationToken);

    public async Task<bool> UpdateAsync(Guid userId, UpdateCustomerProfileRequest request, CancellationToken cancellationToken)
    {
        var firstName = request.FirstName.Trim();
        var lastName = request.LastName.Trim();
        var phoneNumber = request.PhoneNumber.Trim();
        var changed = await Eligible(userId).ExecuteUpdateAsync(setters => setters
            .SetProperty(user => user.FirstName, firstName)
            .SetProperty(user => user.LastName, lastName)
            .SetProperty(user => user.PhoneNumber, phoneNumber)
            .SetProperty(user => user.UpdatedAt, DateTimeOffset.UtcNow), cancellationToken);
        if (changed == 1) logger.LogInformation("Customer {CustomerId} updated their profile", userId);
        return changed == 1;
    }
}
