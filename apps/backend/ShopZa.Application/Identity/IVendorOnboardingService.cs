using ShopZa.Contracts.Vendors;

namespace ShopZa.Application.Identity;

public interface IVendorOnboardingService
{
    Task<VendorApplicationResponse?> GetMyApplicationAsync(Guid userId, CancellationToken cancellationToken);
    Task<VendorApplicationResponse?> SaveDraftAsync(
        Guid userId, VendorApplicationDraftRequest request, CancellationToken cancellationToken);
    Task<VendorReviewResult> SubmitAsync(
        Guid userId, string agreementVersion, CancellationToken cancellationToken);
    Task<VendorDocumentSummary?> UploadDocumentAsync(
        Guid userId, string documentType, string fileName, string contentType, long sizeBytes, Stream content,
        CancellationToken cancellationToken);
    Task<VendorDocumentFile?> OpenDocumentAsync(
        Guid? ownerUserId, Guid? vendorId, Guid documentId, CancellationToken cancellationToken);
    Task<IReadOnlyList<VendorStoreResponse>> GetMyStoresAsync(Guid userId, CancellationToken cancellationToken);
    Task<VendorStoreResponse?> CreateStoreAsync(
        Guid userId, VendorStoreRequest request, CancellationToken cancellationToken);
    Task<VendorStoreResponse?> UpdateStoreAsync(
        Guid userId, Guid storeId, VendorStoreRequest request, CancellationToken cancellationToken);
    Task<IReadOnlyList<AdminVendorSummary>> ListVendorsAsync(
        string? status, CancellationToken cancellationToken);
    Task<AdminVendorDetail?> GetVendorAsync(Guid vendorId, CancellationToken cancellationToken);
    Task<VendorReviewResult> ReviewDocumentAsync(
        Guid actorId, Guid vendorId, Guid documentId, bool verified, string? note,
        CancellationToken cancellationToken);
    Task<VendorReviewResult> ReviewVendorAsync(
        Guid actorId, Guid vendorId, bool approved, string? reason,
        CancellationToken cancellationToken);
    Task<VendorReviewResult> ReviewStoreAsync(
        Guid actorId, Guid storeId, bool approved, string? reason,
        CancellationToken cancellationToken);
    Task<IReadOnlyList<VendorStoreResponse>> ListStoresAsync(
        string? status, CancellationToken cancellationToken);
}
