namespace ShopZa.Infrastructure.Uploads;

public interface IUploadScanner
{
    Task ScanAsync(Stream content, CancellationToken cancellationToken);
}

public sealed class UploadScannerUnavailableException(string message, Exception? innerException = null)
    : Exception(message, innerException);
