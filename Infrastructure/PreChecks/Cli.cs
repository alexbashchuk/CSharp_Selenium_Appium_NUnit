using System.Diagnostics;
using System.Text;

namespace CSharp_Appium.Infrastructure.PreChecks;

public static class Cli
{
    public static async Task<(int ExitCode, string StdOut, string StdErr)> RunAsync(
        string fileName,
        string args,
        CancellationToken ct,
        int timeoutMs = 15000)
    {
        var psi = new ProcessStartInfo
        {
            FileName = fileName,
            Arguments = args,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            CreateNoWindow = true,
            WorkingDirectory = AppContext.BaseDirectory,
            StandardOutputEncoding = Encoding.UTF8,
            StandardErrorEncoding = Encoding.UTF8
        };

        using var process = new Process { StartInfo = psi, EnableRaisingEvents = true };

        try
        {
            if (!process.Start())
                throw new InvalidOperationException($"Failed to start process: {fileName} {args}");
        }
        catch (Exception ex)
        {
            throw new InvalidOperationException(
                $"Unable to start process '{fileName}'. Args: {args}\n" +
                $"Original: {ex.GetType().Name}: {ex.Message}", ex);
        }

        var stdOutTask = process.StandardOutput.ReadToEndAsync();
        var stdErrTask = process.StandardError.ReadToEndAsync();

        using var timeoutCts = new CancellationTokenSource(timeoutMs);
        using var linkedCts = CancellationTokenSource.CreateLinkedTokenSource(ct, timeoutCts.Token);

        try
        {
            await process.WaitForExitAsync(linkedCts.Token);
        }
        catch (OperationCanceledException)
        {
            var timedOut = timeoutCts.IsCancellationRequested && !ct.IsCancellationRequested;

            try
            {
                if (!process.HasExited)
                    process.Kill(entireProcessTree: true);
            }
            catch (Exception killEx)
            {
                // Keep it visible during debugging
                Console.Error.WriteLine($"[Cli] Failed to kill process '{fileName}': {killEx}");
            }

            var so = await SafeAwait(stdOutTask);
            var se = await SafeAwait(stdErrTask);

            if (timedOut)
                throw new TimeoutException(
                    $"Command timed out after {timeoutMs}ms: {fileName} {args}\nSTDERR:\n{se}\nSTDOUT:\n{so}");

            throw; // external cancellation
        }

        var stdout = await stdOutTask;
        var stderr = await stdErrTask;

        return (process.ExitCode, stdout, stderr);
    }

    private static async Task<string> SafeAwait(Task<string> t)
    {
        try { return await t; } catch { return ""; }
    }
}