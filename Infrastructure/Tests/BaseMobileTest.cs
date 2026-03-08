using OpenQA.Selenium;
using OpenQA.Selenium.Appium;
using OpenQA.Selenium.Appium.Android;
using OpenQA.Selenium.Appium.Enums;
using System.Diagnostics;

namespace CSharp_Appium.Infrastructure.Tests;

public abstract class BaseMobileTest
{
    protected AndroidDriver driver;

    private const string BaseUrl = "https://alexbashchuk.github.io";

    // Wait until adb transport is stable: shows as 'device' and shell responds.
    /// This targets the exact race that kills Appium session creation.
    private static async Task EnsureAdbOnlineAsync(string serial, int timeoutMs)
    {
        var sw = Stopwatch.StartNew();

        // Basic transport wait
        await RunAdbAsync($"-s {serial} wait-for-device", timeoutMs: Math.Min(30000, timeoutMs));

        while (sw.ElapsedMilliseconds < timeoutMs)
        {
            // Must be listed as "device" (not offline)
            var devices = await RunAdbAsync("devices", timeoutMs: 15000);
            if (devices.Contains($"{serial}\tdevice", StringComparison.OrdinalIgnoreCase))
            {
                // Must be able to execute shell reliably
                var ping = await RunAdbAsync($"-s {serial} shell echo ping", timeoutMs: 15000);
                if (ping.Trim().Contains("ping", StringComparison.OrdinalIgnoreCase))
                    return;
            }

            await Task.Delay(1000);
        }

        throw new TimeoutException($"ADB device {serial} did not reach stable 'device' state within {timeoutMs}ms.");
    }



    /// <summary>
    /// Minimal adb runner (no dependencies).
    /// </summary>
    private static async Task<string> RunAdbAsync(string args, int timeoutMs)
    {
        var psi = new ProcessStartInfo
        {
            FileName = "adb",
            Arguments = args,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            CreateNoWindow = true
        };

        using var p = Process.Start(psi) ?? throw new InvalidOperationException("Failed to start adb process.");
        var stdoutTask = p.StandardOutput.ReadToEndAsync();
        var stderrTask = p.StandardError.ReadToEndAsync();

        var finished = await Task.WhenAny(p.WaitForExitAsync(), Task.Delay(timeoutMs));
        if (finished is not Task && !p.HasExited)
        {
            try { p.Kill(entireProcessTree: true); } catch { }
            throw new TimeoutException($"adb {args} timed out after {timeoutMs}ms");
        }

        var stdout = await stdoutTask;
        var stderr = await stderrTask;

        // For debug if needed:
        // if (p.ExitCode != 0) TestContext.Progress.WriteLine($"[ADB] exit={p.ExitCode} err={stderr}");

        // Appium sometimes treats non-zero as fatal; here we return output so caller can decide.
        // But for wait-for-device it should be fine.
        return string.IsNullOrWhiteSpace(stdout) ? stderr : stdout;
    }

    [OneTimeSetUp]
    public async Task OneTimeSetup()
    {
        var port = GlobalSetup.AppiumPort;
        if (port <= 0)
            throw new InvalidOperationException("AppiumPort not initialized. Ensure GlobalSetup ran.");

        var emulatorSerial = GlobalSetup.EmulatorSerial;
        if (string.IsNullOrWhiteSpace(emulatorSerial))
            throw new InvalidOperationException("EmulatorSerial not initialized. Ensure GlobalSetup ran.");

        var chromedriverPath = Path.Combine(AppContext.BaseDirectory, "Drivers", "chromedriver.exe");
        if (!File.Exists(chromedriverPath))
            throw new FileNotFoundException($"Chromedriver not found at '{chromedriverPath}'.", chromedriverPath);

        var options = new AppiumOptions
        {
            PlatformName = "Android",
            AutomationName = AutomationName.AndroidUIAutomator2,
        };

        // Capabilities: keep consistent. (Either all appium: prefixes or none for appium-only caps.)
        options.AddAdditionalAppiumOption("udid", emulatorSerial);
        options.AddAdditionalAppiumOption("chromedriverExecutable", chromedriverPath);
        options.AddAdditionalAppiumOption("browserName", "Chrome");

        options.AddAdditionalAppiumOption("newCommandTimeout", 300);
        options.AddAdditionalAppiumOption("adbExecTimeout", 60000);
        options.AddAdditionalAppiumOption("uiautomator2ServerInstallTimeout", 60000);
        options.AddAdditionalAppiumOption("uiautomator2ServerLaunchTimeout", 120000);
        options.AddAdditionalAppiumOption("uiautomator2ServerReadTimeout", 120000);

        // Final guard right before session creation
        await EnsureAdbOnlineAsync(emulatorSerial, timeoutMs: 90000);

        var uri = new Uri($"http://127.0.0.1:{port}");

        try
        {
            driver = new AndroidDriver(uri, options);
        }
        catch (WebDriverException ex) when (LooksLikeDeviceOffline(ex))
        {
            TestContext.Progress.WriteLine($"[ADB] Driver createSession failed with device offline. Retrying once...\n{ex.Message}");

            await EnsureAdbOnlineAsync(emulatorSerial, timeoutMs: 90_000);

            driver = new AndroidDriver(uri, options);
        }

        driver.Navigate().GoToUrl(BaseUrl);
        await Task.Delay(1500);
    }

    private static bool LooksLikeDeviceOffline(Exception ex)
    {
        var msg = ex.ToString();
        return msg.Contains("device offline", StringComparison.OrdinalIgnoreCase)
            || msg.Contains("adbExec", StringComparison.OrdinalIgnoreCase)
            || msg.Contains("Error executing adbExec", StringComparison.OrdinalIgnoreCase);
    }


    /*[SetUp]
    public void SetupPerTest()
    {
        // Check if URL still opened without closing browser
        if (!driver.Url.Contains("alexbashchuk.github.io"))
            driver.Navigate().GoToUrl(BaseUrl);
    }*/

    [OneTimeTearDown]
    public void OneTimeTearDown()
    {
        try { driver?.Quit(); }
        finally { driver?.Dispose(); }
    }
}