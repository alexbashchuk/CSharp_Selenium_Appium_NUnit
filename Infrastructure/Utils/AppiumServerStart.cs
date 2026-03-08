using CSharp_Appium.Infrastructure.PreChecks;
using NUnit.Framework;
using System.Diagnostics;
using System.Text;
using System.Text.Json;

namespace CSharp_Appium.Infrastructure.Utils;

public static class AppiumServerStart
{
    public static async Task<(Process Process, int Port)> StartAppiumAsync(int preferredPort, CancellationToken ct)
    {
        Log($"StartAppiumAsync() PID={Environment.ProcessId}, TID={Environment.CurrentManagedThreadId}");

        await AppiumChecks.EnsureAppiumInstalledAsync(ct);
        await AppiumChecks.EnsureUiAutomator2DriverInstalledAsync(ct);

        int port = PortChecks.ResolvePort(preferredPort);
        Log($"Appium port selected: {port}");

        var (fileName, arguments) = ResolveAppiumEntrypoint(port);

        var psi = new ProcessStartInfo
        {
            FileName = fileName,
            Arguments = arguments,
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            CreateNoWindow = true,
            WorkingDirectory = Environment.CurrentDirectory
        };

        // Made for diagnostics to verify the exact command being run since PATH / install issues are common failure points.
        Log("=== AppiumServerStart fingerprint: ===");
        Log($"FileName: {psi.FileName}");
        Log($"Arguments: {psi.Arguments}");
        Log($"WorkingDirectory: {psi.WorkingDirectory}");

        var stdout = new RingBuffer(300);
        var stderr = new RingBuffer(300);

        var proc = new Process { StartInfo = psi, EnableRaisingEvents = true };

        proc.OutputDataReceived += (_, e) =>
        {
            if (e.Data is null) return;
            stdout.Add(e.Data);
            TestContext.Progress.WriteLine("[APPIUM] " + e.Data);
        };

        proc.ErrorDataReceived += (_, e) =>
        {
            if (e.Data is null) return;
            stderr.Add(e.Data);
            TestContext.Progress.WriteLine("[APPIUM-ERR] " + e.Data);
        };

        try
        {
            if (!proc.Start())
                throw new InvalidOperationException("Failed to start Appium process (Process.Start returned false).");
        }
        catch (Exception ex)
        {
            throw new InvalidOperationException(
                $"Unable to start Appium process. FileName='{psi.FileName}' Args='{psi.Arguments}'. " +
                $"This is usually PATH / install / permissions. See inner exception.", ex);
        }

        proc.BeginOutputReadLine();
        proc.BeginErrorReadLine();

        // Give the process a moment to fail fast (bad args / missing node / etc.)
        await Task.Delay(400, ct);

        if (proc.HasExited)
        {
            throw new InvalidOperationException(
                "Appium exited immediately.\n" +
                $"ExitCode={proc.ExitCode}\n" +
                $"Launch: {psi.FileName} {psi.Arguments}\n\n" +
                "STDOUT (tail):\n" + stdout.Dump() + "\n\n" +
                "STDERR (tail):\n" + stderr.Dump());
        }

        await WaitForAppiumReadyAsync(port, ct);

        Log($"Appium is ready on port {port}. PID={proc.Id}");
        return (proc, port);
    }

    /* Next function resolves the most reliable Appium entrypoint on Windows.
     Priority:
     1) %APPDATA%\npm\appium.cmd (best for VS test runner)
     2) PATH appium.cmd via cmd using found Appium path
     3) PATH appium via cmd /c appium (last resort)
    */
    private static (string FileName, string Arguments) ResolveAppiumEntrypoint(int port)
    {
        // Appium 2/3 default base path is "/" so don't set /wd/hub.
        // Also don't enable insecure chromedriver autodownload here since we will use a pinned driver executable.
        string args = $"server --port {port}";

        // 1) Preferred: global npm bin under current user
        var npmBin = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            "npm");

        var appiumCmdFull = Path.Combine(npmBin, "appium.cmd");
        if (File.Exists(appiumCmdFull))
            return (appiumCmdFull, args);

        // 2) If appium.cmd is on PATH, use it directly
        var whereAppiumCmd = TryWhere("appium.cmd");
        if (!string.IsNullOrWhiteSpace(whereAppiumCmd))
            return (whereAppiumCmd!, args);

        // 3) Last resort: run via cmd.exe (depends on PATH inside test runner)
        return ("cmd.exe", $"/c appium {args}");
    }

    private static string? TryWhere(string exeName)
    {
        try
        {
            var psi = new ProcessStartInfo
            {
                FileName = "cmd.exe",
                Arguments = $"/c where {exeName}",
                UseShellExecute = false,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                CreateNoWindow = true
            };

            using var p = Process.Start(psi);
            if (p is null) return null;

            var output = p.StandardOutput.ReadToEnd();
            p.WaitForExit(2000);

            // where can return multiple lines; take first existing file
            var lines = output
                .Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries)
                .Select(x => x.Trim());

            foreach (var line in lines)
            {
                if (File.Exists(line))
                    return line;
            }

            return null;
        }
        catch
        {
            return null;
        }
    }

    // Waits for Appium to be responsive by polling /status endpoint. Handles common for Appium 2 endpoint variant and response formats.
    private static async Task WaitForAppiumReadyAsync(int port, CancellationToken ct)
    {
        using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(3) };

        var endpoint = new Uri($"http://127.0.0.1:{port}/status");       // Appium 2/3 default

        var sw = Stopwatch.StartNew();
        
        while (sw.Elapsed < TimeSpan.FromMinutes(2))
        {
            ct.ThrowIfCancellationRequested();

            try
            {
                using var resp = await http.GetAsync(endpoint, ct);
                if (!resp.IsSuccessStatusCode) continue;

                var body = await resp.Content.ReadAsStringAsync(ct);
                if (IsReadyStatus(body)) return;
            }
            catch
            {
                // retry
            }

            await Task.Delay(250, ct);
        }

        throw new TimeoutException("Appium did not become ready within 2 minutes.");
    }

    // Parses Appium /status response to check if server is ready. Handles common variants.
    private static bool IsReadyStatus(string json)
    {
        try
        {
            using var doc = JsonDocument.Parse(json);
            var root = doc.RootElement;

            // Appium typically responds like: { "value": { "ready": true, ... } }
            if (root.TryGetProperty("value", out var value) &&
                value.ValueKind == JsonValueKind.Object &&
                value.TryGetProperty("ready", out var ready1) &&
                ready1.ValueKind == JsonValueKind.True)
                return true;

            // Some variants might have { "ready": true }
            if (root.TryGetProperty("ready", out var ready2) &&
                ready2.ValueKind == JsonValueKind.True)
                return true;

            return false;
        }
        catch
        {
            return false;
        }
    }

    private static void Log(string message) =>
        TestContext.Progress.WriteLine($"[AppiumServerStart] {message}");

    // Keeps last N log lines for failure diagnostics without unbounded memory.
    private sealed class RingBuffer
    {
        private readonly int _capacity;
        private readonly Queue<string> _q;

        public RingBuffer(int capacity)
        {
            _capacity = Math.Max(10, capacity);
            _q = new Queue<string>(_capacity);
        }

        public void Add(string line)
        {
            if (_q.Count >= _capacity) _q.Dequeue();
            _q.Enqueue(line);
        }

        public string Dump()
        {
            if (_q.Count == 0) return "(no output captured)";
            var sb = new StringBuilder();
            foreach (var line in _q) sb.AppendLine(line);
            return sb.ToString();
        }
    }
}