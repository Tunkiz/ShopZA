using Microsoft.AspNetCore.Identity;

namespace ShopZa.Infrastructure.Identity;

public sealed class ShopZaUser : IdentityUser<Guid>
{
    public ShopZaUser()
    {
        Id = Guid.CreateVersion7();
    }

    public string FirstName { get; set; } = string.Empty;
    public string LastName { get; set; } = string.Empty;
    public string Status { get; set; } = string.Empty;
    public bool AdminAccessDisabled { get; set; }
    public int AdminAccessVersion { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
}
