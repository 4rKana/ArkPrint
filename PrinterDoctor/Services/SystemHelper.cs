using System.Diagnostics;
using System.IO;
using System.Net.Http;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Security.Principal;
using System.Text;
using Microsoft.Win32;
using PrinterDoctor.Models;

namespace PrinterDoctor.Services;

public record CommandResult(int ExitCode, string StandardOutput, string StandardError);
public record HttpProbeResult(bool Reachable, int StatusCode, string StatusText, string Detail);

public static class SystemHelper
{
    private static readonly HttpClient SharedHttpClient = new(new HttpClientHandler
    {
        ServerCertificateCustomValidationCallback = (_, _, _, _) => true
    })
    {
        Timeout = TimeSpan.FromSeconds(4)
    };

    public static OsEnvironmentInfo GetOsEnvironmentInfo()
    {
        var info = new OsEnvironmentInfo();

        try
        {
            using var key = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64)
                .OpenSubKey(@"SOFTWARE\Microsoft\Windows NT\CurrentVersion");
            if (key != null)
            {
                var buildStr = key.GetValue("CurrentBuildNumber")?.ToString() ?? "0";
                _ = int.TryParse(buildStr, out int build);
                info.BuildNumber = build;

                var displayVer = key.GetValue("DisplayVersion")?.ToString();
                var edition = key.GetValue("EditionID")?.ToString() ?? "";
                string osFamily = build >= 22000 ? "Windows 11" : "Windows 10";
                info.WindowsName = string.IsNullOrWhiteSpace(displayVer)
                    ? $"{osFamily} {edition} (Build {build})".Trim()
                    : $"{osFamily} {displayVer} (Build {build})";
            }
        }
        catch
        {
            info.WindowsName = Environment.OSVersion.VersionString;
            info.BuildNumber = Environment.OSVersion.Version.Build;
        }

        try
        {
            using var identity = WindowsIdentity.GetCurrent();
            var principal = new WindowsPrincipal(identity);
            info.IsAdministrator = principal.IsInRole(WindowsBuiltInRole.Administrator);
        }
        catch
        {
            info.IsAdministrator = false;
        }

        try
        {
            foreach (var ni in NetworkInterface.GetAllNetworkInterfaces())
            {
                if (ni.OperationalStatus != OperationalStatus.Up)
                    continue;
                if (ni.NetworkInterfaceType == NetworkInterfaceType.Loopback ||
                    ni.NetworkInterfaceType == NetworkInterfaceType.Tunnel)
                    continue;

                var props = ni.GetIPProperties();
                foreach (var ua in props.UnicastAddresses)
                {
                    if (ua.Address.AddressFamily != AddressFamily.InterNetwork)
                        continue;

                    var ip = ua.Address.ToString();
                    if (ip.StartsWith("127.") || ip.StartsWith("169.254."))
                        continue;

                    info.LocalIpv4Addresses.Add(ip);
                }
            }
        }
        catch
        {
            // Ignore network enumeration errors
        }

        return info;
    }

    public static int? ReadDwordRegistry(RegistryHive hive, string subKey, string valueName)
    {
        try
        {
            using var baseKey = RegistryKey.OpenBaseKey(hive, RegistryView.Registry64);
            using var key = baseKey.OpenSubKey(subKey, false);
            var val = key?.GetValue(valueName);
            if (val == null) return null;
            return Convert.ToInt32(val);
        }
        catch
        {
            return null;
        }
    }

    public static void WriteDwordRegistry(RegistryHive hive, string subKey, string valueName, int value)
    {
        using var baseKey = RegistryKey.OpenBaseKey(hive, RegistryView.Registry64);
        using var key = baseKey.CreateSubKey(subKey, true)
            ?? throw new InvalidOperationException($"Gagal membuka registry: {subKey}");
        key.SetValue(valueName, value, RegistryValueKind.DWord);
    }

    public static async Task<(bool Success, long RoundtripMs, string StatusText)> TestPingAsync(string host, int timeoutMs = 2000)
    {
        try
        {
            using var ping = new Ping();
            var reply = await ping.SendPingAsync(host, timeoutMs);
            return reply.Status == IPStatus.Success
                ? (true, reply.RoundtripTime, "Success")
                : (false, 0, reply.Status.ToString());
        }
        catch (Exception ex)
        {
            return (false, 0, ex.Message);
        }
    }

    public static async Task<bool> TestTcpPortAsync(string host, int port, int timeoutMs = 2500)
    {
        try
        {
            using var client = new TcpClient();
            using var cts = new CancellationTokenSource(timeoutMs);
            await client.ConnectAsync(host, port, cts.Token);
            return client.Connected;
        }
        catch
        {
            return false;
        }
    }

    public static async Task<HttpProbeResult> ProbeIppEndpointAsync(string host, string path)
    {
        var cleanPath = string.IsNullOrWhiteSpace(path) ? "printers/" : path.Trim().TrimStart('/');
        var url = $"http://{host.Trim()}:631/{cleanPath}";

        try
        {
            using var req = new HttpRequestMessage(HttpMethod.Get, url);
            using var resp = await SharedHttpClient.SendAsync(req);
            int code = (int)resp.StatusCode;
            return new HttpProbeResult(true, code, resp.StatusCode.ToString(), $"URL: {url} -> HTTP {code} ({resp.StatusCode})");
        }
        catch (TaskCanceledException)
        {
            return new HttpProbeResult(false, 0, "Timeout", $"Koneksi HTTP/IPP ke {url} timeout.");
        }
        catch (Exception ex)
        {
            return new HttpProbeResult(false, 0, "Unreachable", $"Gagal menghubungi {url}: {ex.Message}");
        }
    }

    public static int GetStuckSpoolFileCount()
    {
        try
        {
            var spoolDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System), "spool", "PRINTERS");
            if (!Directory.Exists(spoolDir)) return 0;
            return Directory.GetFiles(spoolDir).Length;
        }
        catch
        {
            return -1;
        }
    }

    public static bool IsMscmsPresentInDriverCache()
    {
        var path = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System), @"spool\drivers\x64\3\mscms.dll");
        return File.Exists(path);
    }

    public static async Task<string> GetServiceStateAsync(string serviceName)
    {
        var res = await RunCommandAsync("sc.exe", $"query \"{serviceName}\"", 8000);
        var text = res.StandardOutput;
        if (text.Contains("RUNNING", StringComparison.OrdinalIgnoreCase)) return "Running";
        if (text.Contains("STOPPED", StringComparison.OrdinalIgnoreCase)) return "Stopped";
        if (text.Contains("START_PENDING", StringComparison.OrdinalIgnoreCase)) return "Starting";
        if (text.Contains("STOP_PENDING", StringComparison.OrdinalIgnoreCase)) return "Stopping";
        return "NotFound/Unknown";
    }

    public static Task<string> GetSpoolerServiceStateAsync() => GetServiceStateAsync("spooler");

    public static async Task<CommandResult> RunCommandAsync(string fileName, string arguments, int timeoutMs = 20000)
    {
        using var proc = new Process();
        proc.StartInfo = new ProcessStartInfo
        {
            FileName = fileName,
            Arguments = arguments,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            CreateNoWindow = true,
            StandardOutputEncoding = Encoding.UTF8,
            StandardErrorEncoding = Encoding.UTF8
        };

        proc.Start();
        var stdOutTask = proc.StandardOutput.ReadToEndAsync();
        var stdErrTask = proc.StandardError.ReadToEndAsync();

        using var cts = new CancellationTokenSource(timeoutMs);
        try
        {
            await proc.WaitForExitAsync(cts.Token);
        }
        catch (OperationCanceledException)
        {
            try { proc.Kill(entireProcessTree: true); } catch { }
            return new CommandResult(-1, string.Empty, $"Timeout setelah {timeoutMs / 1000} detik.");
        }

        var stdout = await stdOutTask;
        var stderr = await stdErrTask;
        return new CommandResult(proc.ExitCode, stdout.Trim(), stderr.Trim());
    }

    public static Task<CommandResult> RunPowerShellAsync(string script, int timeoutMs = 30000)
    {
        var wrapped = "$OutputEncoding = [Console]::OutputEncoding = [System.Text.Encoding]::UTF8;\n" + script;
        var bytes = Encoding.Unicode.GetBytes(wrapped);
        var encoded = Convert.ToBase64String(bytes);
        return RunCommandAsync(
            "powershell.exe",
            $"-NoProfile -NonInteractive -ExecutionPolicy Bypass -EncodedCommand {encoded}",
            timeoutMs);
    }

    public static string EscapePsSingleQuoted(string input) =>
        (input ?? string.Empty).Replace("'", "''");
}
