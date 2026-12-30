using System.ComponentModel.DataAnnotations;

namespace ShopZa.Contracts.Vendors;

public sealed record VendorApplicationDraftRequest(
    [MaxLength(150)] string? BusinessName,
    [MaxLength(100)] string? TradingName,
    [MaxLength(40)] string? RegistrationNumber,
    [RegularExpression(@"^[0-9]{10}$")] string? VatNumber,
    [MaxLength(40)] string? BusinessType,
    [MaxLength(150)] string? ContactPerson,
    [EmailAddress, MaxLength(256)] string? Email,
    [MaxLength(40)] string? PhoneNumber,
    [MaxLength(300)] string? BusinessAddress,
    [MaxLength(100)] string? City,
    [MaxLength(40)] string? Province,
    VendorStoreDraftRequest? FirstStore);

public sealed record VendorStoreDraftRequest(
    [MaxLength(80)] string? Name,
    [MaxLength(300)] string? Address,
    [MaxLength(100)] string? City,
    [MaxLength(40)] string? Province,
    [MaxLength(10)] string? PostalCode,
    [MaxLength(40)] string? PhoneNumber,
    [MaxLength(100)] string? MainCategory,
    bool? CollectionEnabled,
    IReadOnlyDictionary<string, StoreOpeningHours>? OperatingHours,
    IReadOnlyList<StoreServiceAreaRequest>? ServiceAreas);

public sealed record StoreOpeningHours(bool Closed, string? OpensAt, string? ClosesAt);

public sealed record VendorApplicationSubmitRequest(
    [Required, MaxLength(100)] string AgreementVersion);

public sealed record VendorDocumentSummary(
    Guid Id,
    string DocumentType,
    string FileName,
    string VerificationStatus,
    DateTimeOffset SubmittedAt,
    string? ReviewNote,
    string ScanStatus);

public sealed record VendorApplicationResponse(
    Guid Id,
    string Status,
    string VerificationStatus,
    string BusinessName,
    string TradingName,
    string RegistrationNumber,
    string? VatNumber,
    string BusinessType,
    string ContactPerson,
    string Email,
    string PhoneNumber,
    string? BusinessAddress,
    string City,
    string Province,
    string? ReviewReason,
    DateTimeOffset? SubmittedAt,
    IReadOnlyList<VendorDocumentSummary> Documents,
    VendorStoreResponse? FirstStore);

public sealed record VendorStoreRequest(
    [Required, StringLength(80, MinimumLength = 3)] string Name,
    [Required, StringLength(300, MinimumLength = 3)] string Address,
    [Required, StringLength(100, MinimumLength = 2)] string City,
    [Required, StringLength(40, MinimumLength = 2)] string Province,
    [StringLength(10)] string? PostalCode,
    [Required, StringLength(40, MinimumLength = 7)] string PhoneNumber,
    [Required, StringLength(100, MinimumLength = 2)] string MainCategory,
    bool CollectionEnabled,
    IReadOnlyDictionary<string, StoreOpeningHours> OperatingHours,
    IReadOnlyList<StoreServiceAreaRequest> ServiceAreas);

public sealed record StoreServiceAreaRequest(
    [Required, RegularExpression("^(Province|City|Suburb|PostalCode|RadiusKm)$")] string AreaType,
    [Required, StringLength(150, MinimumLength = 2)] string AreaValue);

public sealed record VendorStoreResponse(
    Guid Id,
    string Name,
    string Address,
    string City,
    string Province,
    string? PostalCode,
    string PhoneNumber,
    string MainCategory,
    bool CollectionEnabled,
    string Status,
    string? ReviewReason,
    IReadOnlyDictionary<string, StoreOpeningHours> OperatingHours,
    IReadOnlyList<StoreServiceAreaRequest> ServiceAreas);

public sealed record AdminVendorSummary(
    Guid Id,
    string BusinessName,
    string TradingName,
    string ContactPerson,
    string Email,
    string Status,
    string VerificationStatus,
    DateTimeOffset CreatedAt,
    DateTimeOffset? SubmittedAt);

public sealed record AdminVendorDetail(
    Guid Id,
    string BusinessName,
    string TradingName,
    string RegistrationNumber,
    string? VatNumber,
    string BusinessType,
    string ContactPerson,
    string Email,
    string PhoneNumber,
    string? BusinessAddress,
    string City,
    string Province,
    string Status,
    string VerificationStatus,
    string AgreementVersion,
    DateTimeOffset? AgreementAcceptedAt,
    DateTimeOffset? SubmittedAt,
    DateTimeOffset? ReviewedAt,
    string? ReviewReason,
    IReadOnlyList<VendorDocumentSummary> Documents,
    IReadOnlyList<VendorStoreResponse> Stores);

public sealed record VendorDocumentReviewRequest([MaxLength(1000)] string? Note);

public sealed record VendorReviewReasonRequest(
    [Required, StringLength(1000, MinimumLength = 10)] string Reason);

public enum VendorReviewResult
{
    Success,
    NotFound,
    InvalidState,
    DocumentsIncomplete,
    Forbidden,
    InvalidReason,
    AgreementUnavailable,
    InvalidAgreement
}

public sealed record VendorDocumentFile(
    Stream Content,
    string ContentType,
    string FileName);
