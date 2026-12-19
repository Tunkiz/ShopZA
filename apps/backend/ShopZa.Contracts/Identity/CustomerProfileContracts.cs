using System.ComponentModel.DataAnnotations;

namespace ShopZa.Contracts.Identity;

public sealed record CustomerProfile(string FirstName, string LastName, string Email, string? PhoneNumber);

public sealed record UpdateCustomerProfileRequest(
    [Required, StringLength(100)] string FirstName,
    [Required, StringLength(100)] string LastName,
    [Required, Phone, StringLength(40)] string PhoneNumber);
