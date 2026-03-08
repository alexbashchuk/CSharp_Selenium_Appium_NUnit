namespace CSharp_Appium.Infrastructure.Utils
{
    /*
    One-time, global cleanup. Should be run just once per full test run (even across processes),
    then never again to prevent kill environments for parallel tests.
    */
    public static class ProcessCleanupOnce
    {
        private static int _ranInThisProcess = 0;

        // Change the name if you have multiple repos/solutions using same machine
        private const string MutexName = @"Global\CSharp_Appium_ProcessCleanupOnce_v1";

        public static async Task RunOnceBeforeAllAsync(CancellationToken ct)
        {
            // In-process guard
            if (Interlocked.Exchange(ref _ranInThisProcess, 1) == 1)
                return;

            using var mutex = new Mutex(false, MutexName);

            var gotMutex = false;
            try
            {
                try
                {
                    gotMutex = mutex.WaitOne(TimeSpan.FromSeconds(60));
                }
                catch (AbandonedMutexException)
                {
                    // Previous run crashed while holding it. We now own it.
                    gotMutex = true;
                }

                if (!gotMutex)
                {
                    TestContext.Progress.WriteLine("[CLEANUP] Mutex wait timeout. Skipping cleanup to avoid killing parallel envs.");
                    return;
                }

                TestContext.Progress.WriteLine("[CLEANUP] Killing ALL Appium + AVD processes (one-time) ...");

                // IMPORTANT: NO NEED to use AWAIT while holding a Mutex (thread-affine).
                KillAllAvdsAsync(ct).GetAwaiter().GetResult();
                KillAllAppiumAsync(ct).GetAwaiter().GetResult();

                TestContext.Progress.WriteLine("[CLEANUP] Done.");
            }
            finally
            {
                if (gotMutex)
                    mutex.ReleaseMutex();
            }

            // Optionally yield back to async world
            await Task.CompletedTask;
        }

        private static async Task KillAllAvdsAsync(CancellationToken ct)
        {
            // Kills emulator.exe + its child processes (qemu, etc.)
            // If none exist, taskkill returns non-zero; that's OK.
            await BestEffortAsync("cmd.exe", "/c taskkill /IM emulator.exe /T /F", ct);

            /* // Optional extra pattern (usually not needed on Windows, but can be applied without problems):
            await BestEffortAsync("cmd.exe", "/c taskkill /IM qemu-system-x86_64.exe /T /F", ct);*/
        }

        private static async Task KillAllAppiumAsync(CancellationToken ct)
        {
            // If you installed Appium as appium.exe (less common), kill it:
            await BestEffortAsync("cmd.exe", "/c taskkill /IM appium.exe /T /F", ct);

            // Kill node.exe processes that are actually Appium (but NOT every node.exe).
            // This uses PowerShell to filter by CommandLine.
            var ps =
                "Get-CimInstance Win32_Process " +
                "| Where-Object { $_.Name -eq 'node.exe' -and $_.CommandLine -match 'appium' } " +
                "| ForEach-Object { try { Stop-Process -Id $_.ProcessId -Force -ErrorAction Stop; " +
                "Write-Output (\"Killed Appium node PID=\" + $_.ProcessId) } catch {} }";

            // -ExecutionPolicy bypass need to work in many corporate Windows setups and I made it here for demo if somebodu run it on corporate computer. 
            await BestEffortAsync(
                "powershell.exe",
                $"-NoProfile -ExecutionPolicy Bypass -Command \"{ps}\"",
                ct);
        }

        private static async Task BestEffortAsync(string file, string args, CancellationToken ct)
        {
            try
            {
                var (code, stdout, stderr) = await CSharp_Appium.Infrastructure.PreChecks.Cli.RunAsync(
                    file, args, ct, timeoutMs: 30000);

                if (!string.IsNullOrWhiteSpace(stdout))
                    TestContext.Progress.WriteLine(stdout.Trim());

                // Non-zero is OK for "nothing to kill" situations.
                if (code != 0 && !string.IsNullOrWhiteSpace(stderr))
                    TestContext.Progress.WriteLine(stderr.Trim());
            }
            catch (Exception ex)
            {
                // Cleanup must never fail the run; it’s best-effort.
                TestContext.Progress.WriteLine($"[CLEANUP] Cleanup process before tests set run failed: {file} {args}\n{ex.Message}");
            }
        }
    }
}