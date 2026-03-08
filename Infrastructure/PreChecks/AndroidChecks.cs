namespace CSharp_Appium.Infrastructure.PreChecks;

public static class AndroidChecks
{
    public static async Task EnsureAdbAvailableAsync(CancellationToken ct)
    {
        var (exitCode, stdOut, stdErr) = await Cli.RunAsync("adb", "version", ct);

        if (exitCode != 0)
            throw new InvalidOperationException(
                $"adb is not available. Exit={exitCode}\n{stdErr}\n{stdOut}");

        var sdk = Environment.GetEnvironmentVariable("ANDROID_SDK_ROOT")
               ?? Environment.GetEnvironmentVariable("ANDROID_HOME");

        if (string.IsNullOrWhiteSpace(sdk) || !Directory.Exists(sdk))
            Console.WriteLine("WARN: ANDROID_SDK_ROOT/ANDROID_HOME not set or not found.");
    }
}