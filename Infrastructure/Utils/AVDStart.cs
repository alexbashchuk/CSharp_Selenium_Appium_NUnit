using CSharp_Appium.Infrastructure.PreChecks;
using System.Diagnostics;
using System.Text;

namespace CSharp_Appium.Infrastructure.Utils;

public static class AvdStart
{
    // Starts AVD emulator process and waits until it's fully booted.
    // Returns the emulator Process.
    public static async Task<(Process process, string serial)> StartAvdAsync(string avdName, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(avdName))
            throw new ArgumentException("AVD name is required", nameof(avdName));

        // Make sure adb is up
        await RunCliAsync("adb", "start-server", ct, timeoutMs: 15000);

        // Resolve emulator.exe explicitly
        var sdkRoot = Environment.GetEnvironmentVariable("ANDROID_SDK_ROOT")
                  ?? Environment.GetEnvironmentVariable("ANDROID_HOME");

        if (string.IsNullOrWhiteSpace(sdkRoot))
            throw new InvalidOperationException("ANDROID_SDK_ROOT/ANDROID_HOME is not set.");

        var emulatorPath = Path.Combine(sdkRoot, "emulator", "emulator.exe");

        var args =
            $"-avd \"{avdName}\" " +
            "-no-snapshot-load -no-snapshot-save -netdelay none -netspeed full -no-boot-anim";

        var psi = new ProcessStartInfo
        {
            FileName = emulatorPath,
            Arguments = args,

            // IMPORTANT: need to avoid redirect deadlock OR drain it because emulator writes a lot to stdout/stderr and able to stack if not read (drained to somewhere in memory)
            UseShellExecute = true,
            CreateNoWindow = true
            /* Use next lines if problems with emulator start happens and need to debug it redirect output to memory
            RedirectStandardOutput = true,
            RedirectStandardError = true,*/
        };


        var emulatorProcess = Process.Start(psi)
            ?? throw new InvalidOperationException("Failed to start emulator process.");
        /* Use next lines if problems with emulator start happens and need to debug it by redirecting output to eny logger or console
        emulatorProcess.OutputDataReceived += (_, __) => { };
        emulatorProcess.ErrorDataReceived += (_, __) => { };
        emulatorProcess.BeginOutputReadLine();
        emulatorProcess.BeginErrorReadLine();*/

        // Wait until adb sees ANY emulator
        var serial = await WaitForSingleOnlineEmulatorSerialAsync(ct);

        // Wait until Android boot completed (use serial-specific waits)
        await WaitForBootCompletedAsync(serial, ct);

        // Wakeup and Unlock - deprecated due to more reliable wake/unlock functions made later
        /*await RunCliAsync("adb", $"-s {serial} shell input keyevent 224", ct, timeoutMs: 7000); // WAKEUP
        await RunCliAsync("adb", $"-s {serial} shell input keyevent 82", ct, timeoutMs: 7000);  // MENU/UNLOCK*/

        // Try to unlock AVD (non-fatal if it fails)
        await TryUnlockAsync(serial, ct);

        return (emulatorProcess, serial);
    }

    private static async Task<string> WaitForSingleOnlineEmulatorSerialAsync(CancellationToken ct)
    {
        var sw = Stopwatch.StartNew();
        string? candidate = null;
        var stableCount = 0;

        while (sw.Elapsed < TimeSpan.FromMinutes(5))
        {
            ct.ThrowIfCancellationRequested();

            var (code, stdout, stderr) = await RunCliAsync("adb", "devices", ct, timeoutMs: 15000);

            if (code == 0 && !string.IsNullOrWhiteSpace(stdout))
            {
                var lines = stdout.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);

                var deviceLines = lines
                    .SkipWhile(l => !l.StartsWith("List of devices attached", StringComparison.OrdinalIgnoreCase))
                    .Skip(1);

                var onlineEmulators = deviceLines
                    .Select(l => l.Split(new[] { '\t', ' ' }, StringSplitOptions.RemoveEmptyEntries))
                    .Where(p => p.Length >= 2 && p[1].Equals("device", StringComparison.OrdinalIgnoreCase))
                    .Select(p => p[0])
                    .Where(s => s.StartsWith("emulator-", StringComparison.OrdinalIgnoreCase))
                    .Distinct(StringComparer.OrdinalIgnoreCase)
                    .ToList();

                if (onlineEmulators.Count == 1)
                {
                    var serial = onlineEmulators[0];

                    // same serial as last iteration? count stability; otherwise reset
                    if (!string.Equals(candidate, serial, StringComparison.OrdinalIgnoreCase))
                    {
                        candidate = serial;
                        stableCount = 0;
                    }

                    // NEW: must be able to run adb shell successfully
                    var (c2, out2, _) = await RunCliAsync("adb", $"-s {serial} shell echo ping", ct, timeoutMs: 15000);
                    if (c2 == 0 && out2.Trim().Contains("ping", StringComparison.OrdinalIgnoreCase))
                    {
                        stableCount++;
                        if (stableCount >= 3) // 3 consecutive good polls
                            return serial;
                    }
                    else
                    {
                        stableCount = 0;
                    }
                }
                else if (onlineEmulators.Count > 1)
                {
                    throw new InvalidOperationException(
                        $"Multiple online emulators detected: {string.Join(", ", onlineEmulators)}. " +
                        "Shut down other emulators or pin to a specific serial/udid.");
                }
            }
            else if (code != 0)
            {
                TestContext.Progress.WriteLine($"adb devices failed: exit={code}\n{stderr}\n{stdout}");
            }

            await Task.Delay(1000, ct);
        }

        throw new TimeoutException("No single online emulator appeared in 'adb devices' within 5 minutes.");
    }

    private static async Task<(int ExitCode, string StdOut, string StdErr)> RunCliAsync(
    string fileName, string args, CancellationToken ct, int timeoutMs)
    {
        var psi = new ProcessStartInfo
        {
            FileName = fileName,
            Arguments = args,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            CreateNoWindow = true
        };
        // Start process to get output info
        using var p = new Process { StartInfo = psi };
        var stdout = new StringBuilder();
        var stderr = new StringBuilder();

        p.OutputDataReceived += (_, e) => { if (e.Data != null) stdout.AppendLine(e.Data); };
        p.ErrorDataReceived += (_, e) => { if (e.Data != null) stderr.AppendLine(e.Data); };

        p.Start();
        p.BeginOutputReadLine();
        p.BeginErrorReadLine();

        using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeoutCts.CancelAfter(timeoutMs);

        try
        {
            await p.WaitForExitAsync(timeoutCts.Token);
        }
        catch (OperationCanceledException)
        {
            try { if (!p.HasExited) p.Kill(entireProcessTree: true); } catch { }
            throw new TimeoutException($"{fileName} {args} timed out after {timeoutMs}ms");
        }

        return (p.ExitCode, stdout.ToString(), stderr.ToString());
    }

    private static async Task WaitForBootCompletedAsync(string serial, CancellationToken ct)
    {
        var sw = Stopwatch.StartNew();

        while (sw.Elapsed < TimeSpan.FromMinutes(8))
        {
            ct.ThrowIfCancellationRequested();

            var (code1, sysBoot, _) = await RunCliAsync("adb", $"-s {serial} shell getprop sys.boot_completed", ct, 15000);
            var (code2, devBoot, _) = await RunCliAsync("adb", $"-s {serial} shell getprop dev.bootcomplete", ct, 15000);

            var sysOk = code1 == 0 && sysBoot.Trim() == "1";
            var devOk = code2 == 0 && devBoot.Trim() == "1";

            if (sysOk || devOk)
            {
                // Extra “device is usable” check (prevents UIA2 instrumentation timeout)
                var (code3, pmOut, _) = await RunCliAsync("adb", $"-s {serial} shell cmd package list packages", ct, 20000);
                if (code3 == 0 && !string.IsNullOrWhiteSpace(pmOut))
                    return;
            }

            await Task.Delay(1500, ct);
        }

        throw new TimeoutException($"Emulator {serial} did not finish boot within 8 minutes.");
    }

    private static async Task TryUnlockAsync(string serial, CancellationToken ct)
    {
        try
        {
            // Wake
            var (code1, out1, err1) = await Cli.RunAsync(
                "adb",
                $"-s {serial} shell input keyevent 224",
                ct,
                timeoutMs: 10_000);

            if (code1 != 0)
            {
                TestContext.Progress.WriteLine(
                    $"[BOOT][UNLOCK] WAKEUP failed. Exit={code1}\nSTDOUT:\n{out1}\nSTDERR:\n{err1}");
                return; // no point continuing
            }

            // Unlock
            var (code2, out2, err2) = await Cli.RunAsync(
                "adb",
                $"-s {serial} shell input keyevent 82",
                ct,
                timeoutMs: 10_000);

            if (code2 != 0)
            {
                TestContext.Progress.WriteLine(
                    $"[BOOT][UNLOCK] MENU/unlock failed. Exit={code2}\nSTDOUT:\n{out2}\nSTDERR:\n{err2}");
                return;
            }
            // Additional attempt to dismiss keyguard in case input keyevent 82 is not enough (some Android versions/skins may require it)
            await Cli.RunAsync("adb", $"-s {serial} shell wm dismiss-keyguard", ct, timeoutMs: 10_000);

            TestContext.Progress.WriteLine("[BOOT][UNLOCK] Unlock commands sent.");
        }
        catch (OperationCanceledException)
        {
            // Respect cancellation (don’t treat as error noise)
            throw;
        }
        catch (Exception ex)
        {
            // Non-fatal, but log *why* we couldn’t unlock AVD
            TestContext.Progress.WriteLine($"[BOOT][UNLOCK] Exception while unlocking: {ex}");
        }
    }
}