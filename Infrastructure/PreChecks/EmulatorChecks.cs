namespace CSharp_Appium.Infrastructure.PreChecks;

public static class EmulatorChecks
{
    public static async Task EnsureAvdExistsAsync(string avdName, CancellationToken ct)
    {
        var (code, outp, err) = await Cli.RunAsync(
            "emulator",
            "-list-avds",
            ct,
            timeoutMs: 15000);

        if (code != 0)
            throw new InvalidOperationException(
                $"emulator not available. Exit={code}\n{err}\n{outp}");

        var avds = outp
            .Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries)
            .Select(a => a.Trim())
            .ToArray();

        if (!avds.Any(a => a.Equals(avdName, StringComparison.OrdinalIgnoreCase)))
            throw new InvalidOperationException(
                $"AVD '{avdName}' not found. Available: {string.Join(", ", avds)}");
    }
}
