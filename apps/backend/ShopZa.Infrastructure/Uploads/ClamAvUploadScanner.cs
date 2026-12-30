using System.Buffers.Binary;
using System.Net.Sockets;
using System.Text;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace ShopZa.Infrastructure.Uploads;

public sealed class ClamAvUploadScanner(
    IConfiguration configuration,
    ILogger<ClamAvUploadScanner>? logger = null) : IUploadScanner
{
    private readonly ILogger<ClamAvUploadScanner> logger = logger ?? NullLogger<ClamAvUploadScanner>.Instance;

    public async Task ScanAsync(Stream content, CancellationToken cancellationToken)
    {
        var host = configuration["Uploads:ScannerHost"];
        if (string.IsNullOrWhiteSpace(host))
        {
            logger.LogError("The upload malware scanner host is not configured.");
            throw new UploadScannerUnavailableException("The upload malware scanner is not configured.");
        }

        if (!int.TryParse(configuration["Uploads:ScannerPort"], out var port) || port is <= 0 or > 65535)
        {
            logger.LogError("The upload malware scanner port is not configured.");
            throw new UploadScannerUnavailableException("The upload malware scanner port is not configured.");
        }

        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(TimeSpan.FromSeconds(30));
        try
        {
            await ScanCoreAsync(content, host, port, timeout.Token);
        }
        catch (OperationCanceledException exception) when (!cancellationToken.IsCancellationRequested)
        {
            logger.LogWarning(exception, "The upload malware scan timed out.");
            throw new UploadScannerUnavailableException("The upload malware scan timed out.", exception);
        }
        catch (UploadScannerUnavailableException exception)
        {
            logger.LogWarning(exception, "The upload malware scanner did not return a valid result.");
            throw;
        }
        catch (Exception exception) when (exception is SocketException or IOException)
        {
            logger.LogWarning(exception, "The upload malware scanner is unavailable.");
            throw new UploadScannerUnavailableException("The upload malware scanner is unavailable.", exception);
        }
    }

    private async Task ScanCoreAsync(Stream content, string host, int port, CancellationToken cancellationToken)
    {
        using var client = new TcpClient();
        await client.ConnectAsync(host, port, cancellationToken);
        await using var stream = client.GetStream();

        await stream.WriteAsync(Encoding.ASCII.GetBytes("zINSTREAM\0"), cancellationToken);
        var buffer = new byte[81920];
        int bytesRead;
        while ((bytesRead = await content.ReadAsync(buffer, cancellationToken)) > 0)
        {
            var length = new byte[4];
            BinaryPrimitives.WriteUInt32BigEndian(length, (uint)bytesRead);
            await stream.WriteAsync(length, cancellationToken);
            await stream.WriteAsync(buffer.AsMemory(0, bytesRead), cancellationToken);
        }
        await stream.WriteAsync(new byte[4], cancellationToken);
        await stream.FlushAsync(cancellationToken);

        var responseBytes = new byte[1024];
        var count = 0;
        while (count < responseBytes.Length)
        {
            var read = await stream.ReadAsync(responseBytes.AsMemory(count, 1), cancellationToken);
            if (read == 0)
                throw new UploadScannerUnavailableException("The upload malware scanner returned an incomplete result.");
            if (responseBytes[count] == 0)
                break;
            count++;
        }
        if (count == responseBytes.Length)
            throw new UploadScannerUnavailableException("The upload malware scanner returned an oversized result.");

        var response = Encoding.ASCII.GetString(responseBytes, 0, count);
        if (response.StartsWith("stream: ", StringComparison.Ordinal) &&
            response.EndsWith(" FOUND", StringComparison.Ordinal))
        {
            logger.LogWarning("An uploaded file failed the malware scan.");
            throw new InvalidDataException("The uploaded file failed the malware scan.");
        }
        if (!string.Equals(response, "stream: OK", StringComparison.Ordinal))
            throw new UploadScannerUnavailableException("The upload malware scanner did not complete the scan.");
    }
}
