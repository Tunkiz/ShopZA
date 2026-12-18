using System.ComponentModel.DataAnnotations;

namespace ShopZa.Contracts.Identity;

public sealed record RegisterCustomerRequest(
    [Required, StringLength(100)] string FirstName,
    [Required, StringLength(100)] string LastName,
    [Required, EmailAddress, StringLength(256)] string Email,
    [Required, Phone, StringLength(40)] string PhoneNumber,
    [Required, StringLength(128, MinimumLength = 8)] string Password);

public sealed record VerifyEmailRequest(
    Guid? UserId,
    [Required, StringLength(2048, MinimumLength = 1)] string Token);

public sealed record ResendVerificationRequest(
    [Required, EmailAddress, StringLength(256)] string Email);
