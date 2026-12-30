using System.Buffers.Binary;
using System.Net;
using System.Net.Sockets;
using System.Text;
using Microsoft.Extensions.Configuration;
using ShopZa.Infrastructure.Uploads;

namespace ShopZa.IntegrationTests;

public sealed class ClamAvUploadScannerTests
{
    [Theory]
    [InlineData("stream: OK\0", true)]
    [InlineData("stream: Eicar-Test-Signature FOUND\0", false)]
    public async Task ScansStreamAndInterpretsNullTerminatedResult(string response, bool clean)
    {
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        var scanner = CreateScanner(((IPEndPoint)listener.LocalEndpoint).Port);
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        var server = RespondAsync(listener, response, timeout.Token);
        await using var content = new MemoryStream("hello"u8.ToArray());

        if (clean)
            await scanner.ScanAsync(content, timeout.Token);
        else
            await Assert.ThrowsAsync<InvalidDataException>(() => scanner.ScanAsync(content, timeout.Token));

        await server;
    }

    [Theory]
    [InlineData("stream: ERROR\0")]
    [InlineData("stream: OK extra\0")]
    [InlineData("stream: OK")]
    public async Task RejectsInvalidScannerResponses(string response)
    {
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        var scanner = CreateScanner(((IPEndPoint)listener.LocalEndpoint).Port);
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        var server = RespondAsync(listener, response, timeout.Token);
        await using var content = new MemoryStream("hello"u8.ToArray());

        await Assert.ThrowsAsync<UploadScannerUnavailableException>(() => scanner.ScanAsync(content, timeout.Token));
        await server;
    }

    [Fact]
    public async Task ScannerConnectionFailureIsUnavailable()
    {
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        var port = ((IPEndPoint)listener.LocalEndpoint).Port;
        listener.Stop();
        await using var content = new MemoryStream("hello"u8.ToArray());
        await Assert.ThrowsAsync<UploadScannerUnavailableException>(
            () => CreateScanner(port).ScanAsync(content, CancellationToken.None));
    }

    [ClamAvFact]
    public async Task RealScannerAcceptsCleanContentAndRejectsEicar()
    {
        var scanner = CreateScanner(int.Parse(Environment.GetEnvironmentVariable("SHOPZA_TEST_CLAMAV_PORT")!));
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(30));
        await using var clean = new MemoryStream("safe test content"u8.ToArray());
        await scanner.ScanAsync(clean, timeout.Token);

        var eicar = "X5O!P%@AP[4\\PZX54(P^)7CC)7}" + "$EICAR-STANDARD-ANTIVIRUS-TEST-FILE!$H+H*";
        await using var infected = new MemoryStream(Encoding.ASCII.GetBytes(eicar));
        await Assert.ThrowsAsync<InvalidDataException>(() => scanner.ScanAsync(infected, timeout.Token));
    }

    private static ClamAvUploadScanner CreateScanner(int port) => new(
        new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Uploads:ScannerHost"] = "127.0.0.1",
            ["Uploads:ScannerPort"] = port.ToString()
        }).Build());

    private static async Task RespondAsync(TcpListener listener, string response, CancellationToken cancellationToken)
    {
        using var client = await listener.AcceptTcpClientAsync(cancellationToken);
        await using var stream = client.GetStream();
        var command = new byte[10];
        await stream.ReadExactlyAsync(command, cancellationToken);
        Assert.Equal("zINSTREAM\0", Encoding.ASCII.GetString(command));
        var length = new byte[4];
        await stream.ReadExactlyAsync(length, cancellationToken);
        var bytes = new byte[checked((int)BinaryPrimitives.ReadUInt32BigEndian(length))];
        await stream.ReadExactlyAsync(bytes, cancellationToken);
        Assert.Equal("hello", Encoding.ASCII.GetString(bytes));
        await stream.ReadExactlyAsync(length, cancellationToken);
        Assert.Equal(0u, BinaryPrimitives.ReadUInt32BigEndian(length));
        await stream.WriteAsync(Encoding.ASCII.GetBytes(response), cancellationToken);
    }

    public sealed class ClamAvFactAttribute : FactAttribute
    {
        public ClamAvFactAttribute()
        {
            if (string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("SHOPZA_TEST_CLAMAV_PORT")))
                Skip = "Set SHOPZA_TEST_CLAMAV_PORT to run real ClamAV tests.";
        }
    }
}
