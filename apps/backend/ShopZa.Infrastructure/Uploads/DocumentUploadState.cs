namespace ShopZa.Infrastructure.Uploads;

internal static class DocumentUploadState
{
    public static bool CanUpload(string status, string? verificationStatus, string? scanStatus) =>
        status is "Draft" or "Rejected" ||
        (status is "Submitted" or "UnderReview" or "Approved" &&
         (verificationStatus == "Rejected" || scanStatus == UploadScanStatus.Failed));
}
