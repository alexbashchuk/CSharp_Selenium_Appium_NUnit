using CSharp_Appium.Infrastructure.Utils;
using CSharp_Appium.Infrastructure.PreChecks;
using System.Diagnostics;

namespace CSharp_Appium.Infrastructure.Tests;

[SetUpFixture]
public class GlobalSetup
{
    public static int AppiumPort { get; private set; }

    private static Process? _emulator;
    private static Process? _appium;
    public static string? EmulatorSerial { get; private set; }

    [OneTimeSetUp]
    public async Task BeforeAll()
    {

        var ct = CancellationToken.None;

        TestContext.Progress.WriteLine("[BOOT] BeforeAll started");
        var sw = Stopwatch.StartNew();
        TestContext.Progress.WriteLine("[BOOT] CleanupOnce start");

        // Run global kill ONCE for the entire test run (safe for future parallel)
        await ProcessCleanupOnce.RunOnceBeforeAllAsync(ct);

        TestContext.Progress.WriteLine($"[BOOT] CleanupOnce done in {sw.Elapsed}");
        TestContext.Progress.WriteLine("[BOOT] EnvironmentBootstrap.StartAsync start");

        var (emulatorProc, serial, appiumProc, port) = await EnvironmentBootstrap.StartAsync(
            avdName: "Pixel_8",
            preferredAppiumPort: 4723,
            ct: ct);

        _emulator = emulatorProc;
        _appium = appiumProc;
        AppiumPort = port;
        EmulatorSerial = serial;
        TestContext.Progress.WriteLine($"[BOOT] EnvironmentBootstrap.StartAsync done in {sw.Elapsed}");
    }

    [OneTimeTearDown]
    public async Task AfterAll()
    {
        try
        {
            if (!string.IsNullOrWhiteSpace(EmulatorSerial))
                await Cli.RunAsync("adb", $"-s {EmulatorSerial} emu kill", CancellationToken.None, 15000);
        }
        catch (Exception ex)
        {
            TestContext.Progress.WriteLine($"[TEARDOWN] adb emu kill failed:\n{ex}");
        }

        try
        {
            if (_emulator is { HasExited: false })
            {
                if (!_emulator.WaitForExit(20_000))
                    _emulator.Kill(entireProcessTree: true);

                _emulator.WaitForExit(10_000);
            }
        }
        catch (Exception ex)
        {
            TestContext.Progress.WriteLine($"[TEARDOWN] Emulator process stop failed:\n{ex}");
        }

        try
        {
            using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(2) };
            await http.GetAsync($"http://127.0.0.1:{AppiumPort}/shutdown");
        }
        catch { /* ignore */ }

        if (_appium is { HasExited: false })
            _appium.Kill(entireProcessTree: true);
    }
}