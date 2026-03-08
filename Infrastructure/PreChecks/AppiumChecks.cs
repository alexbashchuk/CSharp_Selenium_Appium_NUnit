using CSharp_Appium.Infrastructure.Utils;

namespace CSharp_Appium.Infrastructure.PreChecks;

public static class AppiumChecks
{
    private static string NpmGlobalBin =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "npm");

    private static string AppiumCmdPath => Path.Combine(NpmGlobalBin, "appium.cmd");
    private static string AppiumPs1Path => Path.Combine(NpmGlobalBin, "appium.ps1");

    public static async Task EnsureAppiumInstalledAsync(CancellationToken ct)
    {
        var (code, outp, err) = await TryRunAppiumAsync("--version", ct, timeoutMs: 15000);
        if (code != 0)
            throw new InvalidOperationException($"Appium not available. Exit={code}\n{err}\n{outp}");
    }

    public static async Task EnsureUiAutomator2DriverInstalledAsync(CancellationToken ct)
    {
        var (code, outp, err) = await TryRunAppiumAsync("driver list --installed", ct, timeoutMs: 30000);
        if (code != 0)
            throw new InvalidOperationException($"Cannot query appium drivers. Exit={code}\n{err}\n{outp}");

        var text = (outp + "\n" + err).ToLowerInvariant();
        if (!text.Contains("uiautomator2"))
            throw new InvalidOperationException(
                "UiAutomator2 driver not installed. Install via: appium driver install uiautomator2");
    }

    private static async Task<(int ExitCode, string StdOut, string StdErr)> TryRunAppiumAsync(
        string args,
        CancellationToken ct,
        int timeoutMs)
    {
        // 1) Prefer absolute appium.cmd if present (most stable on Windows)
        if (File.Exists(AppiumCmdPath))
            return await Cli.RunAsync(AppiumCmdPath, args, ct, timeoutMs);

        // 2) Fallback to PowerShell shim if only .ps1 exists
        if (File.Exists(AppiumPs1Path))
            return await Cli.RunAsync("powershell.exe",
                $"-NoProfile -ExecutionPolicy Bypass -File \"{AppiumPs1Path}\" {args}",
                ct,
                timeoutMs);

        // 3) Fallback to PATH-based commands (less reliable under VS runner)
        Exception? lastEx = null;

        foreach (var (file, prefix) in new (string File, string PrefixArgs)[]
                 {
                     ("appium.cmd", ""),
                     ("appium", ""),
                     ("npx", "appium ")
                 })
        {
            try
            {
                return await Cli.RunAsync(file, prefix + args, ct, timeoutMs);
            }
            catch (Exception ex)
            {
                lastEx = ex;
            }
        }

        throw new InvalidOperationException(
            $"Appium command could not be executed. " +
            $"Checked '{AppiumCmdPath}' and '{AppiumPs1Path}', then tried: appium.cmd, appium, npx appium. " +
            $"Ensure Node.js is installed and Appium is installed globally (npm i -g appium).",
            lastEx);
    }
}