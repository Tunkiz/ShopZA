namespace ShopZa.Infrastructure.Persistence;

public sealed class Vendor
{
    public Guid Id { get; set; }
    public required string BusinessName { get; set; }
    public required string TradingName { get; set; }
    public required string RegistrationNumber { get; set; }
    public string? VatNumber { get; set; }
    public required string BusinessType { get; set; }
    public required string ContactPerson { get; set; }
    public required string Email { get; set; }
    public required string PhoneNumber { get; set; }
    public string? BusinessAddress { get; set; }
    public required string City { get; set; }
    public required string Province { get; set; }
    public required string Status { get; set; }
    public required string VerificationStatus { get; set; }
    public required string AgreementVersion { get; set; }
    public DateTimeOffset? AgreementAcceptedAt { get; set; }
    public DateTimeOffset? SubmittedAt { get; set; }
    public Guid? ReviewedBy { get; set; }
    public DateTimeOffset? ReviewedAt { get; set; }
    public string? ReviewReason { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
}
