using System.ComponentModel.DataAnnotations;

namespace ShopZa.Contracts.Identity;

public sealed record RegisterVendorRequest(
    [Required, StringLength(100)] string FirstName,
    [Required, StringLength(100)] string LastName,
    [Required, EmailAddress, StringLength(256)] string Email,
    [Required, Phone, StringLength(40)] string PhoneNumber,
    [Required, StringLength(128, MinimumLength = 8)] string Password,
    bool Accepted,
    [Required, StringLength(2048)] string TermsUrl,
    [Required, StringLength(100)] string TermsVersion,
    [Required, StringLength(2048)] string PrivacyUrl,
    [Required, StringLength(100)] string PrivacyVersion,
    [Required, StringLength(2000)] string ConsentText,
    [Required, StringLength(100)] string ConsentVersion);

public sealed record VerifyVendorEmailRequest(
    [property: System.Text.Json.Serialization.JsonConverter(typeof(CompactGuidConverter))]
    [Required] Guid? UserId,
    [Required, StringLength(2000, MinimumLength = 1)] string Token);
