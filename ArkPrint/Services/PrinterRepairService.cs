using System.IO;
using System.Text;
using Microsoft.Win32;

namespace ArkPrint.Services;

public class PrinterRepairService
{
    private const string TaskName = "AutoReconnectPrinterJaringan";
    private const string TaskDir = @"C:\ProgramData\PrinterAutoReconnect";

    private static string L(string id, string en) => LocalizationService.Pick(id, en);

    public async Task<(bool Success, string Summary)> FixClientAllAsync(
        string targetIp,
        string shareName,
        string username,
        string password,
        Action<string> log)
    {
        log("=== Memulai Perbaikan Otomatis Mode Client (v2.0) ===");

        await SetPublicProfilesToPrivateAsync(log);
        await EnsureCorePrintingServicesAsync(isServer: false, log);
        ApplyClientRegistryFixes(log);
        await EnsureMscmsAndSpoolPermissionsAsync(log);
        await FlushNetworkCachesAsync(log);
        await CleanSpoolerAndRestartAsync(log);

        if (string.IsNullOrWhiteSpace(targetIp))
        {
            log("IP Server kosong — perbaikan sistem lokal selesai tanpa menyambungkan printer.");
            return (true, "Perbaikan jaringan, service inti, Registry RPC/SMB, modul mscms.dll, dan Print Spooler selesai.");
        }

        var ip = targetIp.Trim();
        var smb = await EstablishSmbSessionAsync(ip, username, password, log);
        if (!smb.Success)
        {
            return (false, smb.Message);
        }

        if (string.IsNullOrWhiteSpace(shareName))
        {
            return (true, $"Perbaikan sistem & autentikasi SMB ke {ip} berhasil. Isi ShareName untuk menyambungkan printer.");
        }

        var share = shareName.Trim();
        var uncPath = $@"\\{ip}\{share}";

        log($"Mendaftarkan printer secara Global (Per-Machine /ga): {uncPath}");
        await SystemHelper.RunCommandAsync("rundll32.exe", $"printui.dll,PrintUIEntry /ga /n \"{uncPath}\" /q", 25000);

        log("Merestart Print Spooler untuk mengaktifkan koneksi Global...");
        await RestartSpoolerOnlyAsync();
        await Task.Delay(2500);

        await EstablishSmbSessionAsync(ip, username, password, log);

        log($"Menyambungkan printer ke sesi aktif: {uncPath}");
        var escapedUnc = SystemHelper.EscapePsSingleQuoted(uncPath);
        var addRes = await SystemHelper.RunPowerShellAsync(
            $"try {{ Add-Printer -ConnectionName '{escapedUnc}' -ErrorAction Stop; Write-Output 'ADD_OK' }} catch {{ Write-Output ('ADD_ERR:' + $_.Exception.Message) }}",
            30000);

        if (addRes.StandardOutput.Contains("ADD_OK"))
        {
            log($"[BERHASIL] Printer {uncPath} berhasil terhubung!");
            return (true, $"Printer {uncPath} berhasil diperbaiki dan terhubung.");
        }

        log($"Add-Printer info: {addRes.StandardOutput}. Mencoba PrintUI (/in)...");
        await SystemHelper.RunCommandAsync("rundll32.exe", $"printui.dll,PrintUIEntry /in /n \"{uncPath}\"", 25000);

        var escapedShare = SystemHelper.EscapePsSingleQuoted(share);
        var verify = await SystemHelper.RunPowerShellAsync(
            $"(Get-Printer -ErrorAction SilentlyContinue | Where-Object {{ $_.Name -like '*{escapedShare}*' }}).Count",
            12000);

        if (int.TryParse(verify.StandardOutput.Trim(), out int count) && count > 0)
        {
            log($"[BERHASIL] Printer '{share}' terverifikasi aktif di Windows.");
            return (true, $"Printer {uncPath} berhasil terhubung dan terverifikasi.");
        }

        log("[PERINGATAN] Koneksi langsung SMB belum berhasil. Coba gunakan fitur 'Pasang via Local Port (Anti-Hilang)'.");
        return (false, "Perbaikan sistem selesai, tetapi koneksi langsung SMB belum berhasil. Coba tombol 'Pasang via Local Port' atau jalankan Mode Server di PC Host.");
    }

    public async Task<(bool Success, string Summary)> InstallViaLocalPortAsync(
        string targetIp,
        string shareName,
        string localPrinterName,
        string driverName,
        string username,
        string password,
        Action<string> log)
    {
        if (string.IsNullOrWhiteSpace(targetIp) || string.IsNullOrWhiteSpace(shareName))
            return (false, "IP Server dan ShareName printer wajib diisi.");
        if (string.IsNullOrWhiteSpace(driverName))
            return (false, "Pilih driver printer terlebih dahulu.");

        var ip = targetIp.Trim();
        var share = shareName.Trim();
        var printerName = string.IsNullOrWhiteSpace(localPrinterName) ? $"{share}_Jaringan" : localPrinterName.Trim();
        var portName = $@"\\{ip}\{share}";

        log($"=== Memasang Printer via Local Port (Anti-Hilang): {printerName} -> {portName} ===");

        await SetPublicProfilesToPrivateAsync(log);
        await EnsureCorePrintingServicesAsync(isServer: false, log);
        ApplyClientRegistryFixes(log);

        var smb = await EstablishSmbSessionAsync(ip, username, password, log);
        if (!smb.Success)
        {
            log($"[PERINGATAN] Sesi SMB memberi peringatan: {smb.Message}. Tetap melanjutkan pembuatan Local Port...");
        }

        var ePort = SystemHelper.EscapePsSingleQuoted(portName);
        var eName = SystemHelper.EscapePsSingleQuoted(printerName);
        var eDriver = SystemHelper.EscapePsSingleQuoted(driverName);

        var ps = $$"""
            $ErrorActionPreference = 'Stop'
            if (-not (Get-PrinterPort -Name '{{ePort}}' -ErrorAction SilentlyContinue)) {
                Add-PrinterPort -Name '{{ePort}}'
            }
            if (Get-Printer -Name '{{eName}}' -ErrorAction SilentlyContinue) {
                Remove-Printer -Name '{{eName}}'
            }
            Add-Printer -Name '{{eName}}' -DriverName '{{eDriver}}' -PortName '{{ePort}}'
            Write-Output 'LOCALPORT_OK'
            """;

        var res = await SystemHelper.RunPowerShellAsync(ps, 30000);
        if (!res.StandardOutput.Contains("LOCALPORT_OK"))
        {
            var err = string.IsNullOrWhiteSpace(res.StandardError) ? res.StandardOutput : res.StandardError;
            log($"[GAGAL] Gagal membuat Local Port / Printer: {err}");
            return (false, $"Gagal memasang via Local Port: {err}");
        }

        log("Menguji restart Print Spooler untuk memastikan printer tidak hilang...");
        await RestartSpoolerOnlyAsync();
        await Task.Delay(2000);

        var verify = await SystemHelper.RunPowerShellAsync(
            $"if (Get-Printer -Name '{eName}' -ErrorAction SilentlyContinue) {{ 'FOUND' }} else {{ 'MISSING' }}",
            10000);

        if (verify.StandardOutput.Contains("FOUND"))
        {
            log($"[BERHASIL] Printer '{printerName}' tetap aman setelah restart Print Spooler!");
            return (true, $"Printer '{printerName}' berhasil dipasang via Local Port ({portName}) dan lolos uji restart Spooler.");
        }

        return (false, "Printer dibuat tetapi tidak terdeteksi setelah restart Spooler.");
    }

    // --- LAN / WSD / TCP-IP 9100 / LPR 515 REPAIRS ---

    public async Task<(bool Success, string Summary)> ConvertWsdToTcpIpAsync(
        string existingPrinterName,
        string staticPrinterIp,
        Action<string> log)
    {
        if (string.IsNullOrWhiteSpace(existingPrinterName))
            return (false, "Pilih printer yang ingin dikonversi dari WSD ke TCP/IP.");
        if (string.IsNullOrWhiteSpace(staticPrinterIp))
            return (false, "Masukkan alamat IP statis printer LAN/Wi-Fi tersebut.");

        var ip = staticPrinterIp.Trim();
        var portName = $"IP_{ip}_9100";
        log($"=== Mengonversi '{existingPrinterName}' ke Standard TCP/IP Port ({portName}, SNMP=Off) ===");

        var ePrinter = SystemHelper.EscapePsSingleQuoted(existingPrinterName);
        var ePort = SystemHelper.EscapePsSingleQuoted(portName);
        var eIp = SystemHelper.EscapePsSingleQuoted(ip);

        var ps = $$"""
            $ErrorActionPreference = 'Stop'
            if (-not (Get-PrinterPort -Name '{{ePort}}' -ErrorAction SilentlyContinue)) {
                Add-PrinterPort -Name '{{ePort}}' -PrinterHostAddress '{{eIp}}' -PortNumber 9100
            }
            Set-Printer -Name '{{ePrinter}}' -PortName '{{ePort}}'
            $wmi = Get-CimInstance -ClassName Win32_Printer -Filter "Name='{{ePrinter}}'" -ErrorAction SilentlyContinue
            if ($wmi) {
                $wmi | Set-CimInstance -Property @{ WorkOffline = $false } -ErrorAction SilentlyContinue
            }
            Write-Output 'WSD_CONVERT_OK'
            """;

        var res = await SystemHelper.RunPowerShellAsync(ps, 25000);
        if (!res.StandardOutput.Contains("WSD_CONVERT_OK"))
        {
            var err = string.IsNullOrWhiteSpace(res.StandardError) ? res.StandardOutput : res.StandardError;
            log($"[GAGAL] {err}");
            return (false, $"Gagal mengonversi ke TCP/IP Port: {err}");
        }

        // Disable SNMP on the newly created port to prevent false Offline status
        DisableSnmpRegistryForPort(portName, log);
        await RestartSpoolerOnlyAsync();
        await Task.Delay(1500);

        log($"[BERHASIL] Printer '{existingPrinterName}' kini menggunakan Standard TCP/IP Port {ip}:9100 (SNMP nonaktif, anti-Offline).");
        return (true, $"Berhasil! Printer '{existingPrinterName}' sudah pindah ke TCP/IP Port {ip}:9100 (SNMP nonaktif & WorkOffline=False).");
    }

    public async Task<(bool Success, string Summary)> DisableSnmpOnAllTcpIpPortsAsync(Action<string> log)
    {
        log("=== Menonaktifkan SNMP Status pada semua Standard TCP/IP Port ===");
        int changed = 0;

        try
        {
            using var baseKey = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64);
            using var portsKey = baseKey.OpenSubKey(@"SYSTEM\CurrentControlSet\Control\Print\Monitors\Standard TCP/IP Port\Ports", true);
            if (portsKey != null)
            {
                foreach (var portName in portsKey.GetSubKeyNames())
                {
                    using var pKey = portsKey.OpenSubKey(portName, true);
                    if (pKey == null) continue;
                    var val = pKey.GetValue("SNMP Enabled");
                    if (val == null || Convert.ToInt32(val) != 0)
                    {
                        pKey.SetValue("SNMP Enabled", 0, RegistryValueKind.DWord);
                        log($"SNMP dinonaktifkan pada port: {portName}");
                        changed++;
                    }
                }
            }
        }
        catch (Exception ex)
        {
            log($"[ERROR] Gagal mengubah registry port TCP/IP: {ex.Message}");
            return (false, $"Gagal menonaktifkan SNMP: {ex.Message}");
        }

        if (changed > 0)
        {
            await RestartSpoolerOnlyAsync();
            log($"[BERHASIL] SNMP dinonaktifkan pada {changed} port & Print Spooler direstart.");
            return (true, $"SNMP Status berhasil dinonaktifkan pada {changed} port TCP/IP (mencegah Offline & Timeout/0x000003e3).");
        }

        log("[INFO] Semua port Standard TCP/IP sudah menonaktifkan SNMP.");
        return (true, "Semua port Standard TCP/IP sudah dalam kondisi SNMP nonaktif.");
    }

    public async Task<(bool Success, string Summary)> InstallLanPrinterAsync(
        string printerIp,
        string protocol, // "RAW" or "LPR"
        string lprQueueName,
        string printerName,
        string driverName,
        Action<string> log)
    {
        if (string.IsNullOrWhiteSpace(printerIp))
            return (false, "IP Printer LAN/Wi-Fi wajib diisi.");
        if (string.IsNullOrWhiteSpace(driverName))
            return (false, "Pilih driver printer terlebih dahulu.");

        var ip = printerIp.Trim();
        bool isLpr = string.Equals(protocol, "LPR", StringComparison.OrdinalIgnoreCase);
        var queue = string.IsNullOrWhiteSpace(lprQueueName) ? "LP" : lprQueueName.Trim();
        var name = string.IsNullOrWhiteSpace(printerName) ? $"PrinterLAN_{ip.Replace('.', '_')}" : printerName.Trim();
        var portName = isLpr ? $"LPR_{ip}_{queue}" : $"IP_{ip}_9100";

        log($"=== Memasang Printer LAN '{name}' via {(isLpr ? $"LPR Port 515 (Queue: {queue})" : "RAW Port 9100")} ===");

        var ePort = SystemHelper.EscapePsSingleQuoted(portName);
        var eIp = SystemHelper.EscapePsSingleQuoted(ip);
        var eQueue = SystemHelper.EscapePsSingleQuoted(queue);
        var eName = SystemHelper.EscapePsSingleQuoted(name);
        var eDriver = SystemHelper.EscapePsSingleQuoted(driverName);

        var addPortCmd = isLpr
            ? $"Add-PrinterPort -Name '{ePort}' -PrinterHostAddress '{eIp}' -LprHostAddress '{eIp}' -LprQueueName '{eQueue}' -LprByteCounting"
            : $"Add-PrinterPort -Name '{ePort}' -PrinterHostAddress '{eIp}' -PortNumber 9100";

        var ps = $$"""
            $ErrorActionPreference = 'Stop'
            if (-not (Get-PrinterPort -Name '{{ePort}}' -ErrorAction SilentlyContinue)) {
                {{addPortCmd}}
            }
            if (Get-Printer -Name '{{eName}}' -ErrorAction SilentlyContinue) {
                Remove-Printer -Name '{{eName}}'
            }
            Add-Printer -Name '{{eName}}' -DriverName '{{eDriver}}' -PortName '{{ePort}}'
            Write-Output 'LAN_INSTALL_OK'
            """;

        var res = await SystemHelper.RunPowerShellAsync(ps, 30000);
        if (!res.StandardOutput.Contains("LAN_INSTALL_OK"))
        {
            var err = string.IsNullOrWhiteSpace(res.StandardError) ? res.StandardOutput : res.StandardError;
            log($"[GAGAL] {err}");
            return (false, $"Gagal memasang Printer LAN: {err}");
        }

        DisableSnmpRegistryForPort(portName, log);
        await RestartSpoolerOnlyAsync();
        log($"[BERHASIL] Printer LAN '{name}' berhasil dipasang pada port {portName} (SNMP nonaktif).");
        return (true, $"Printer LAN '{name}' berhasil dipasang via {(isLpr ? "LPR Port 515" : "RAW Port 9100")} (SNMP nonaktif).");
    }

    // --- DRIVER & CSR CACHE FIX (0x00000002, 0x0000007c, 0x0000007e, 0x00000bc4) ---

    public async Task<(bool Success, string Summary)> FixDriverAndCsrCacheAsync(Action<string> log)
    {
        log("=== Memperbaiki Driver (mscms.dll), Izin Spool, & Cache CSR ===");
        await SystemHelper.RunCommandAsync("net.exe", "stop spooler /y", 15000);

        await EnsureMscmsAndSpoolPermissionsAsync(log);

        // Clean corrupt Client Side Rendering cache (fixes 0x00000002, 0x00000bc4, ghost printers)
        log("Membersihkan cache Registry Client Side Rendering (CSR)...");
        try
        {
            using var baseKey = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64);
            using var csrKey = baseKey.OpenSubKey(@"SOFTWARE\Microsoft\Windows NT\CurrentVersion\Print\Providers\Client Side Rendering Print Provider\Servers", true);
            if (csrKey != null)
            {
                int removed = 0;
                foreach (var sub in csrKey.GetSubKeyNames())
                {
                    try
                    {
                        csrKey.DeleteSubKeyTree(sub, false);
                        removed++;
                    }
                    catch { }
                }
                log($"Cache CSR dibersihkan: {removed} entri server lama.");
            }
        }
        catch (Exception ex)
        {
            log($"Info CSR cache: {ex.Message}");
        }

        await CleanSpoolerFilesOnlyAsync(log);
        await SystemHelper.RunCommandAsync("sc.exe", "config spooler start= auto", 10000);
        await SystemHelper.RunCommandAsync("net.exe", "start spooler", 15000);

        log("[BERHASIL] Perbaikan driver mscms.dll, izin spool, & cache CSR selesai.");
        return (true, "Perbaikan mscms.dll (0x0000007e), izin spool\\PRINTERS, dan pembersihan cache CSR (0x00000002) selesai.");
    }

    // --- TARGETED QUICK FIX DISPATCHER (FOR ALL 15 ERRORS) ---

    public async Task<(bool Success, string Summary)> ExecuteQuickFixByKeyAsync(string actionKey, string targetIp, Action<string> log)
    {
        switch (actionKey)
        {
            case "FIX_RPC_SHARING":
                ApplyClientRegistryFixes(log);
                await CleanSpoolerAndRestartAsync(log);
                return (true, L(
                    "Fix 0x0000011b (RpcAuthnLevelPrivacyEnabled = 0) dan restart Spooler selesai.",
                    "0x0000011b fix (RpcAuthnLevelPrivacyEnabled = 0) and Spooler restart complete."));

            case "FIX_0709":
                ApplyClientRegistryFixes(log);
                FixDefaultPrinterRegistry0709(log);
                await CleanSpoolerAndRestartAsync(log);
                return (true, L(
                    "Fix 0x00000709 (RPC Named Pipe + PointAndPrint + kunci Default Printer) selesai.",
                    "0x00000709 fix (RPC Named Pipe + PointAndPrint + Default Printer key) complete."));

            case "FIX_0BC4":
                ApplyClientRegistryFixes(log);
                await EnsureCorePrintingServicesAsync(isServer: false, log);
                await EnsureCorePrintingServicesAsync(isServer: true, log);
                await FixDriverAndCsrCacheAsync(log);
                return (true, L(
                    "Fix 0x00000bc4 (RPC Named Pipe + Discovery FDResPub/fdPHost + bersih cache CSR) selesai.",
                    "0x00000bc4 fix (RPC Named Pipe + Discovery FDResPub/fdPHost + CSR cache clean) complete."));

            case "FIX_ACCESS_DENIED":
                ApplyClientRegistryFixes(log);
                await EnsureMscmsAndSpoolPermissionsAsync(log);
                await ClearCachedCredentialsAsync(targetIp, log);
                await CleanSpoolerAndRestartAsync(log);
                return (true, L(
                    "Fix 0x00000005 (Guest Auth, PointAndPrint, izin folder spool, & reset sesi SMB) selesai.",
                    "0x00000005 fix (Guest Auth, PointAndPrint, spool ACL & SMB session reset) complete."));

            case "FIX_LOGON_FAILURE":
                await ClearCachedCredentialsAsync(targetIp, log);
                return (true, L(
                    "Kredensial lama & sesi SMB telah dihapus (mengatasi 0x0000052e). Silakan masukkan username/password yang benar di Tab Mode Client.",
                    "Old credentials & SMB sessions cleared (0x0000052e). Please re-enter the correct username/password in Client Mode tab."));

            case "FIX_CORE_SERVICES":
            case "FIX_06D9":
                await EnsureCorePrintingServicesAsync(isServer: false, log);
                await EnsureCorePrintingServicesAsync(isServer: true, log);
                await FlushNetworkCachesAsync(log);
                return (true, L(
                    "Layanan MpsSvc (Windows Firewall), RpcEptMapper, RPCSS, Lanman, dan Spooler telah diaktifkan (mengatasi 0x000006d9 & 0x000006ba).",
                    "MpsSvc (Windows Firewall), RpcEptMapper, RPCSS, Lanman, and Spooler services started (fixes 0x000006d9 & 0x000006ba)."));

            case "FIX_NETWORK_SMB":
                await SetPublicProfilesToPrivateAsync(log);
                await EnsureCorePrintingServicesAsync(isServer: false, log);
                await EnsureCorePrintingServicesAsync(isServer: true, log);
                ApplyClientRegistryFixes(log);
                await FlushNetworkCachesAsync(log);
                return (true, L(
                    "Fix 0x00000040 / 0x00000035 (Profil Private, layanan Lanman, SMB Guest/Signing, & Flush DNS/NetBIOS) selesai.",
                    "0x00000040 / 0x00000035 fix (Private profile, Lanman services, SMB Guest/Signing & DNS/NetBIOS flush) complete."));

            case "FIX_DRIVER_CSR":
                return await FixDriverAndCsrCacheAsync(log);

            case "FIX_IO_ABORTED":
                await DisableSnmpOnAllTcpIpPortsAsync(log);
                await CleanSpoolerAndRestartAsync(log);
                return (true, L(
                    "Fix 0x000003e3 (bersihkan antrean macet, matikan SNMP port TCP/IP, & restart Spooler) selesai.",
                    "0x000003e3 fix (clear stuck queue, disable TCP/IP SNMP & restart Spooler) complete."));

            case "FIX_DISABLE_SNMP":
                return await DisableSnmpOnAllTcpIpPortsAsync(log);

            default:
                return (true, L(
                    "Gunakan Tab 'Printer LAN / WSD / IPP' untuk menguji endpoint IPP/CUPS (Port 631) dan melihat kode HTTP 401/403/404.",
                    "Use the 'LAN / WSD / IPP' tab to test Port 631 IPP/CUPS endpoints and inspect HTTP 401/403/404 status codes."));
        }
    }

    // --- AUTO-RECONNECT TASK SCHEDULER ---

    public async Task<(bool Success, string Summary)> InstallAutoReconnectTaskAsync(
        string targetIp,
        string shareName,
        string username,
        string password,
        Action<string> log)
    {
        if (string.IsNullOrWhiteSpace(targetIp) || string.IsNullOrWhiteSpace(shareName))
            return (false, "IP Server dan ShareName printer wajib diisi.");

        var ip = SystemHelper.EscapePsSingleQuoted(targetIp.Trim());
        var share = SystemHelper.EscapePsSingleQuoted(shareName.Trim());
        var user = SystemHelper.EscapePsSingleQuoted(username ?? string.Empty);
        var pass = SystemHelper.EscapePsSingleQuoted(password ?? string.Empty);

        log($"Membuat script Auto-Reconnect di {TaskDir}...");
        Directory.CreateDirectory(TaskDir);

        var psScript = $$"""
            Start-Sleep -Seconds 4
            if ((Get-Service Spooler -ErrorAction SilentlyContinue).Status -ne 'Running') { exit 0 }
            $ip = '{{ip}}'
            $share = '{{share}}'
            $path = "\\$ip\$share"
            if ([string]::IsNullOrEmpty('{{user}}')) {
                & net.exe use "\\$ip\IPC$" "" /user:"" 2>$null | Out-Null
            } else {
                & net.exe use "\\$ip\IPC$" '{{pass}}' /user:'{{user}}' /persistent:yes 2>$null | Out-Null
            }
            $exists = Get-Printer -ErrorAction SilentlyContinue | Where-Object { $_.Name -eq $path -or $_.Name -like ("*" + $share + "*") }
            if (-not $exists) {
                try {
                    Add-Printer -ConnectionName $path -ErrorAction Stop
                } catch {
                    Start-Process rundll32.exe -ArgumentList ("printui.dll,PrintUIEntry /in /q /n `"" + $path + "`"") -Wait
                }
            }
            """;

        var psPath = Path.Combine(TaskDir, "reconnect_printer.ps1");
        await File.WriteAllTextAsync(psPath, psScript, new UTF8Encoding(false));

        var taskXml = $"""
            <?xml version="1.0" encoding="UTF-16"?>
            <Task version="1.2" xmlns="http://schemas.microsoft.com/windows/2004/02/mit/task">
              <Triggers>
                <LogonTrigger>
                  <Enabled>true</Enabled>
                  <Delay>PT10S</Delay>
                </LogonTrigger>
                <EventTrigger>
                  <Enabled>true</Enabled>
                  <Delay>PT5S</Delay>
                  <Subscription>&lt;QueryList&gt;&lt;Query Id="0" Path="System"&gt;&lt;Select Path="System"&gt;*[System[Provider[@Name='Service Control Manager'] and EventID=7036] and EventData[Data[@Name='param1']='Print Spooler']]&lt;/Select&gt;&lt;/Query&gt;&lt;/QueryList&gt;</Subscription>
                </EventTrigger>
              </Triggers>
              <Principals>
                <Principal id="Author">
                  <GroupId>S-1-5-32-545</GroupId>
                  <RunLevel>LeastPrivilege</RunLevel>
                </Principal>
              </Principals>
              <Settings>
                <MultipleInstancesPolicy>IgnoreNew</MultipleInstancesPolicy>
                <DisallowStartIfOnBatteries>false</DisallowStartIfOnBatteries>
                <StopIfGoingOnBatteries>false</StopIfGoingOnBatteries>
                <AllowHardTerminate>true</AllowHardTerminate>
                <StartWhenAvailable>true</StartWhenAvailable>
                <RunOnlyIfNetworkAvailable>true</RunOnlyIfNetworkAvailable>
                <Enabled>true</Enabled>
                <Hidden>true</Hidden>
              </Settings>
              <Actions Context="Author">
                <Exec>
                  <Command>powershell.exe</Command>
                  <Arguments>-NoProfile -WindowStyle Hidden -ExecutionPolicy Bypass -File "{psPath}"</Arguments>
                </Exec>
              </Actions>
            </Task>
            """;

        var xmlPath = Path.Combine(TaskDir, "task.xml");
        await File.WriteAllTextAsync(xmlPath, taskXml, Encoding.Unicode);

        log("Mendaftarkan Task Scheduler (Trigger: Login & Event 7036 Print Spooler)...");
        var res = await SystemHelper.RunCommandAsync("schtasks.exe", $"/create /tn \"{TaskName}\" /xml \"{xmlPath}\" /f", 15000);
        if (res.ExitCode == 0)
        {
            log("[BERHASIL] Task Auto-Reconnect berhasil dipasang.");
            return (true, $"Auto-Reconnect aktif untuk \\\\{targetIp.Trim()}\\{shareName.Trim()}.");
        }

        log($"[GAGAL] schtasks error: {res.StandardError} {res.StandardOutput}");
        return (false, $"Gagal mendaftarkan Task Scheduler: {res.StandardError}");
    }

    public async Task<(bool Success, string Summary)> RemoveAutoReconnectTaskAsync(Action<string> log)
    {
        log("Menghapus Task Auto-Reconnect...");
        await SystemHelper.RunCommandAsync("schtasks.exe", $"/delete /tn \"{TaskName}\" /f", 10000);
        try
        {
            if (Directory.Exists(TaskDir))
                Directory.Delete(TaskDir, true);
        }
        catch (Exception ex)
        {
            log($"Peringatan hapus folder: {ex.Message}");
        }

        log("[OK] Task Auto-Reconnect telah dihapus.");
        return (true, "Auto-Reconnect berhasil dihapus.");
    }

    // --- SERVER / HOST REPAIR ---

    public async Task<(bool Success, string Summary)> FixServerAllAsync(Action<string> log)
    {
        var os = SystemHelper.GetOsEnvironmentInfo();
        log($"=== Memulai Perbaikan Mode Server / Host ({os.WindowsName}) ===");

        await SetPublicProfilesToPrivateAsync(log);
        await EnsureCorePrintingServicesAsync(isServer: true, log);

        log("Membuka Firewall File & Printer Sharing untuk semua subnet (RemoteAddress = Any)...");
        const string fwPs = """
            Get-NetFirewallRule -Name 'FPS-*' -ErrorAction SilentlyContinue | Enable-NetFirewallRule
            Get-NetFirewallRule -Name 'FPS-*' -ErrorAction SilentlyContinue | Get-NetFirewallAddressFilter | Set-NetFirewallAddressFilter -RemoteAddress Any
            Set-SmbServerConfiguration -EnableSMB2Protocol $true -Force -ErrorAction SilentlyContinue
            """;
        await SystemHelper.RunPowerShellAsync(fwPs, 20000);

        await SystemHelper.RunCommandAsync("netsh.exe", "advfirewall firewall delete rule name=\"ArkPrint Allow Cross-Subnet\"", 10000);
        await SystemHelper.RunCommandAsync("netsh.exe", "advfirewall firewall add rule name=\"ArkPrint Allow Cross-Subnet\" dir=in action=allow protocol=TCP localport=135,139,445 remoteip=any", 10000);

        log("Menerapkan fix Registry Host (RPC, Point-and-Print, & SMB Server)...");
        SystemHelper.WriteDwordRegistry(RegistryHive.LocalMachine, @"SYSTEM\CurrentControlSet\Control\Print", "RpcAuthnLevelPrivacyEnabled", 0);
        SystemHelper.WriteDwordRegistry(RegistryHive.LocalMachine, @"SOFTWARE\Policies\Microsoft\Windows NT\Printers\PointAndPrint", "RestrictDriverInstallationToAdministrators", 0);

        if (os.IsWindows11)
        {
            log("Mendeteksi Host Windows 11 — menerapkan fix tambahan agar Client Win 10 dapat terhubung...");
            SystemHelper.WriteDwordRegistry(RegistryHive.LocalMachine, @"SOFTWARE\Policies\Microsoft\Windows NT\Printers\RPC", "RpcUseNamedPipeProtocol", 1);
            SystemHelper.WriteDwordRegistry(RegistryHive.LocalMachine, @"SOFTWARE\Policies\Microsoft\Windows NT\Printers\RPC", "RpcProtocols", 7);
            SystemHelper.WriteDwordRegistry(RegistryHive.LocalMachine, @"SYSTEM\CurrentControlSet\Services\LanmanServer\Parameters", "RequireSecuritySignature", 0);
        }

        await EnsureMscmsAndSpoolPermissionsAsync(log);
        await FlushNetworkCachesAsync(log);
        await CleanSpoolerAndRestartAsync(log);

        log("[BERHASIL] Konfigurasi PC Host selesai diperbaiki.");
        return (true, $"PC Host ({os.WindowsName}) siap dibagikan ke jaringan. IP Host: {os.PrimaryIp}");
    }

    public async Task<(bool Success, string Summary)> ShareLocalPrinterAsync(string printerName, string shareName, Action<string> log)
    {
        if (string.IsNullOrWhiteSpace(printerName))
            return (false, "Pilih printer yang ingin dibagikan.");
        var cleanShare = string.IsNullOrWhiteSpace(shareName)
            ? printerName.Replace(" ", "")
            : shareName.Trim();

        log($"Mengaktifkan Share untuk '{printerName}' dengan ShareName '{cleanShare}'...");
        var ePrinter = SystemHelper.EscapePsSingleQuoted(printerName);
        var eShare = SystemHelper.EscapePsSingleQuoted(cleanShare);

        var res = await SystemHelper.RunPowerShellAsync(
            $"try {{ Set-Printer -Name '{ePrinter}' -Shared $true -ShareName '{eShare}' -ErrorAction Stop; Write-Output 'SHARE_OK' }} catch {{ Write-Output ('SHARE_ERR:' + $_.Exception.Message) }}",
            15000);

        if (res.StandardOutput.Contains("SHARE_OK"))
        {
            log($"[BERHASIL] Printer '{printerName}' kini di-share sebagai '{cleanShare}'.");
            return (true, $"Printer '{printerName}' berhasil dibagikan dengan ShareName: {cleanShare}");
        }

        log($"[GAGAL] {res.StandardOutput} {res.StandardError}");
        return (false, $"Gagal membagikan printer: {res.StandardOutput}");
    }

    public async Task CleanSpoolerAndRestartAsync(Action<string> log)
    {
        log("Menghentikan Print Spooler & membersihkan antrean macet...");
        await SystemHelper.RunCommandAsync("net.exe", "stop spooler /y", 15000);
        await CleanSpoolerFilesOnlyAsync(log);
        await SystemHelper.RunCommandAsync("sc.exe", "config spooler start= auto", 10000);
        await SystemHelper.RunCommandAsync("net.exe", "start spooler", 15000);
        log("Print Spooler kembali aktif (Automatic).");
    }

    public async Task<(bool Success, string Summary)> SendTestPageAsync(string printerName, Action<string> log)
    {
        if (string.IsNullOrWhiteSpace(printerName))
            return (false, "Pilih printer terlebih dahulu.");

        log($"Mengirim halaman uji (Test Page) ke '{printerName}'...");
        var res = await SystemHelper.RunCommandAsync("rundll32.exe", $"printui.dll,PrintUIEntry /k /n \"{printerName}\"", 15000);
        if (res.ExitCode == 0)
        {
            log("[OK] Perintah Test Page telah dikirim ke antrean printer.");
            return (true, $"Test Page dikirim ke '{printerName}'.");
        }

        return (false, $"Gagal mengirim Test Page: {res.StandardError}");
    }

    // --- INTERNAL HELPERS ---

    private static async Task EnsureCorePrintingServicesAsync(bool isServer, Action<string> log)
    {
        var services = isServer
            ? new[] { "RpcEptMapper", "MpsSvc", "LanmanServer", "FDResPub", "Spooler" }
            : new[] { "RpcEptMapper", "MpsSvc", "LanmanWorkstation", "fdPHost", "Spooler" };

        log($"Memastikan layanan inti aktif ({string.Join(", ", services)})...");
        foreach (var svc in services)
        {
            var state = await SystemHelper.GetServiceStateAsync(svc);
            if (!string.Equals(state, "Running", StringComparison.OrdinalIgnoreCase))
            {
                await SystemHelper.RunCommandAsync("sc.exe", $"config \"{svc}\" start= auto", 8000);
                await SystemHelper.RunCommandAsync("net.exe", $"start \"{svc}\"", 12000);
                log($"  -> Layanan {svc} diaktifkan.");
            }
        }
    }

    private static async Task FlushNetworkCachesAsync(Action<string> log)
    {
        log("Membersihkan cache DNS & NetBIOS (ipconfig /flushdns & nbtstat -R)...");
        await SystemHelper.RunCommandAsync("ipconfig.exe", "/flushdns", 8000);
        await SystemHelper.RunCommandAsync("nbtstat.exe", "-R", 8000);
    }

    private static async Task EnsureMscmsAndSpoolPermissionsAsync(Action<string> log)
    {
        var sys32 = Environment.GetFolderPath(Environment.SpecialFolder.System);
        var srcMscms = Path.Combine(sys32, "mscms.dll");
        var dstX64Dir = Path.Combine(sys32, @"spool\drivers\x64\3");
        var dstX64 = Path.Combine(dstX64Dir, "mscms.dll");

        try
        {
            if (File.Exists(srcMscms) && Directory.Exists(dstX64Dir) && !File.Exists(dstX64))
            {
                File.Copy(srcMscms, dstX64, overwrite: false);
                log("[OK] Menyalin mscms.dll ke spool\\drivers\\x64\\3\\ (fix 0x0000007e).");
            }
        }
        catch (Exception ex)
        {
            log($"Info mscms.dll: {ex.Message}");
        }

        var spoolPrintersDir = Path.Combine(sys32, @"spool\PRINTERS");
        if (Directory.Exists(spoolPrintersDir))
        {
            await SystemHelper.RunCommandAsync("icacls.exe", $"\"{spoolPrintersDir}\" /grant *S-1-5-32-544:(OI)(CI)F /grant *S-1-5-18:(OI)(CI)F", 10000);
        }
    }

    private static Task CleanSpoolerFilesOnlyAsync(Action<string> log)
    {
        return Task.Run(() =>
        {
            try
            {
                var spoolDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System), "spool", "PRINTERS");
                if (Directory.Exists(spoolDir))
                {
                    int deleted = 0;
                    foreach (var file in Directory.GetFiles(spoolDir))
                    {
                        try { File.Delete(file); deleted++; } catch { }
                    }
                    log($"File antrean dibersihkan: {deleted} file.");
                }
            }
            catch (Exception ex)
            {
                log($"Peringatan saat membersihkan spool: {ex.Message}");
            }
        });
    }

    private static void FixDefaultPrinterRegistry0709(Action<string> log)
    {
        try
        {
            // Disable Windows auto-managing default printer (frequent trigger for 0x00000709)
            SystemHelper.WriteDwordRegistry(RegistryHive.CurrentUser, @"SOFTWARE\Microsoft\Windows NT\CurrentVersion\Windows", "LegacyDefaultPrinterMode", 1);
            log("Menonaktifkan 'Let Windows manage my default printer' (fix 0x00000709).");
        }
        catch (Exception ex)
        {
            log($"Info registry HKCU 0x00000709: {ex.Message}");
        }
    }

    private static void DisableSnmpRegistryForPort(string portName, Action<string> log)
    {
        try
        {
            using var baseKey = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64);
            using var pKey = baseKey.OpenSubKey($@"SYSTEM\CurrentControlSet\Control\Print\Monitors\Standard TCP/IP Port\Ports\{portName}", true);
            if (pKey != null)
            {
                pKey.SetValue("SNMP Enabled", 0, RegistryValueKind.DWord);
                log($"SNMP Status dinonaktifkan pada port {portName}.");
            }
        }
        catch (Exception ex)
        {
            log($"Info matikan SNMP port {portName}: {ex.Message}");
        }
    }

    private static async Task ClearCachedCredentialsAsync(string targetIp, Action<string> log)
    {
        log("Menghapus kredensial SMB lama di Credential Manager...");
        if (!string.IsNullOrWhiteSpace(targetIp))
        {
            var ip = targetIp.Trim();
            await SystemHelper.RunCommandAsync("cmdkey.exe", $"/delete:{ip}", 8000);
            await SystemHelper.RunCommandAsync("net.exe", $"use \"\\\\{ip}\\IPC$\" /delete /y", 8000);
        }
        else
        {
            await SystemHelper.RunCommandAsync("net.exe", "use * /delete /y", 10000);
        }
    }

    private static async Task SetPublicProfilesToPrivateAsync(Action<string> log)
    {
        log("Mengubah profil jaringan Public menjadi Private...");
        await SystemHelper.RunPowerShellAsync(
            "Get-NetConnectionProfile -ErrorAction SilentlyContinue | Where-Object { $_.NetworkCategory -eq 'Public' } | Set-NetConnectionProfile -NetworkCategory Private",
            15000);
    }

    private static void ApplyClientRegistryFixes(Action<string> log)
    {
        log("Menerapkan fix Registry Client (RPC Named Pipe, 0x0000011b, PointAndPrint, SMB Guest & Signing)...");
        SystemHelper.WriteDwordRegistry(RegistryHive.LocalMachine, @"SOFTWARE\Policies\Microsoft\Windows NT\Printers\RPC", "RpcUseNamedPipeProtocol", 1);
        SystemHelper.WriteDwordRegistry(RegistryHive.LocalMachine, @"SOFTWARE\Policies\Microsoft\Windows NT\Printers\RPC", "RpcProtocols", 7);
        SystemHelper.WriteDwordRegistry(RegistryHive.LocalMachine, @"SYSTEM\CurrentControlSet\Control\Print", "RpcAuthnLevelPrivacyEnabled", 0);
        SystemHelper.WriteDwordRegistry(RegistryHive.LocalMachine, @"SOFTWARE\Policies\Microsoft\Windows NT\Printers\PointAndPrint", "RestrictDriverInstallationToAdministrators", 0);
        SystemHelper.WriteDwordRegistry(RegistryHive.LocalMachine, @"SYSTEM\CurrentControlSet\Services\LanmanWorkstation\Parameters", "AllowInsecureGuestAuth", 1);
        SystemHelper.WriteDwordRegistry(RegistryHive.LocalMachine, @"SYSTEM\CurrentControlSet\Services\LanmanWorkstation\Parameters", "RequireSecuritySignature", 0);
    }

    private static async Task<(bool Success, string Message)> EstablishSmbSessionAsync(string ip, string username, string password, Action<string> log)
    {
        log($"Membuka sesi SMB ke \\\\{ip}\\IPC$ ...");
        await SystemHelper.RunCommandAsync("cmdkey.exe", $"/delete:{ip}", 8000);
        await SystemHelper.RunCommandAsync("net.exe", $"use \"\\\\{ip}\\IPC$\" /delete /y", 8000);

        CommandResult res;
        if (string.IsNullOrWhiteSpace(username))
        {
            res = await SystemHelper.RunCommandAsync("net.exe", $"use \"\\\\{ip}\\IPC$\" \"\" /user:\"\"", 12000);
        }
        else
        {
            await SystemHelper.RunCommandAsync("cmdkey.exe", $"/add:{ip} /user:\"{username}\" /pass:\"{password}\"", 10000);
            res = await SystemHelper.RunCommandAsync("net.exe", $"use \"\\\\{ip}\\IPC$\" \"{password}\" /user:\"{username}\" /persistent:yes", 12000);
        }

        if (res.ExitCode == 0)
        {
            log("[OK] Sesi SMB berhasil tersambung.");
            return (true, "OK");
        }

        var combined = $"{res.StandardError} {res.StandardOutput}";
        if (combined.Contains("1326") || combined.Contains("logon", StringComparison.OrdinalIgnoreCase))
        {
            log("[ERROR 0x0000052e] Username atau Password PC Server salah!");
            return (false, "Gagal login SMB (0x0000052e — Logon Failure). Periksa kembali Username dan Password akun Windows pada PC Server.");
        }
        if (combined.Contains("error 5", StringComparison.OrdinalIgnoreCase) || combined.Contains("Access is denied", StringComparison.OrdinalIgnoreCase))
        {
            log("[ERROR 0x00000005] Akses ditolak oleh PC Server.");
            return (false, "Akses ditolak (0x00000005 — Access is Denied). Coba isi Username & Password akun PC Server, atau cek pengaturan Password Protected Sharing di Host.");
        }
        if (combined.Contains("error 53", StringComparison.OrdinalIgnoreCase))
        {
            log("[ERROR 0x00000035 / Error 53] Jalur jaringan tidak ditemukan.");
            return (false, $"Jalur jaringan ke {ip} tidak ditemukan (Error 53 / 0x00000035). Pastikan IP benar dan jalankan Mode Server di PC Host.");
        }

        log($"Info sesi SMB (exit {res.ExitCode}): {combined}");
        return (true, combined);
    }

    private static async Task RestartSpoolerOnlyAsync()
    {
        await SystemHelper.RunCommandAsync("net.exe", "stop spooler /y", 15000);
        await SystemHelper.RunCommandAsync("net.exe", "start spooler", 15000);
    }
}
