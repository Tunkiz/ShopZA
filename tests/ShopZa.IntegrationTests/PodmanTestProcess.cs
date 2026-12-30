using System.Diagnostics;

namespace ShopZa.IntegrationTests;

internal static class PodmanTestProcess
{
    public static async Task<string> RunPodmanAsync(string[] arguments, string? input = null, string? output = null,
        IReadOnlyDictionary<string, string>? environment = null)
    {
        var start = new ProcessStartInfo("podman")
        {
            UseShellExecute = false, RedirectStandardInput = input is not null,
            RedirectStandardOutput = true, RedirectStandardError = true
        };
        foreach (var argument in arguments) start.ArgumentList.Add(argument);
        if (environment is not null)
            foreach (var item in environment) start.Environment[item.Key] = item.Value;
        using var process = Process.Start(start) ?? throw new InvalidOperationException("Could not start Podman.");
        using var timeout = new CancellationTokenSource(TimeSpan.FromMinutes(2));
        var stderr = process.StandardError.ReadToEndAsync();
        await using var target = output is null ? null : File.Create(output);
        Task<string>? text = null;
        Task stdout;
        if (target is null)
            stdout = text = process.StandardOutput.ReadToEndAsync();
        else
            stdout = process.StandardOutput.BaseStream.CopyToAsync(target, timeout.Token);
        try
        {
            if (input is not null)
            {
                await using var source = File.OpenRead(input);
                await source.CopyToAsync(process.StandardInput.BaseStream, timeout.Token);
                process.StandardInput.Close();
            }
            await process.WaitForExitAsync(timeout.Token);
            await stdout;
        }
        catch
        {
            if (!process.HasExited)
            {
                process.Kill(entireProcessTree: true);
                await process.WaitForExitAsync();
            }
            throw;
        }
        var error = await stderr;
        if (process.ExitCode != 0) throw new InvalidOperationException($"Podman test failed: {error}");
        return text is null ? string.Empty : await text;
    }
}
