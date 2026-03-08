using System.Diagnostics;
using CSharp_Appium.Infrastructure.PreChecks;

namespace CSharp_Appium.Infrastructure.Utils;

public static class EnvironmentBootstrap
{
    public static async Task<(Process Emulator, string EmulatorSerial, Process Appium, int AppiumPort)> StartAsync(
        string avdName,
        int preferredAppiumPort,
        CancellationToken ct)
        {
          
        // 1) Start AVD (this should return the intended serial, e.g. emulator-5554)
        var (emulatorProc, serial) = await AvdStart.StartAvdAsync(avdName, ct);

        //await AndroidChecks.EnsureAdbAvailableAsync(ct); - depricated since AVDStart uses perforn adb checks
        // 2) Ensure AVD exists
        await EmulatorChecks.EnsureAvdExistsAsync(avdName, ct);

        // 3) Start Appium
        Process? appiumProc = null;
        int appiumPort = -1;

        try
        {
            var (proc, port) = await AppiumServerStart.StartAppiumAsync(preferredAppiumPort, ct);
            appiumProc = proc;
            appiumPort = port;
        }
        catch
        {
            if (appiumProc is { HasExited: false })
                appiumProc.Kill(entireProcessTree: true);
            throw;
        }

        return (emulatorProc, serial, appiumProc!, appiumPort);
    }
}