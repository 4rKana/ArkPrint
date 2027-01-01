using System.Text.Json;
using Microsoft.Win32;
using ArkPrint.Models;

namespace ArkPrint.Services;

public class PrinterDiagnosticsService
{
    private static readonly JsonSerializerOptions JsonOpts = new()
    {
        PropertyNameCaseInsensitive = true
    };

    private static string L(string id, string en) => LocalizationService.Pick(id, en);

    public static List<KnownErrorSolution> GetKnownErrorCatalog() => new()
    {
        new KnownErrorSolution
        {
            Code = "0x0000011b",
            Category = L("Sharing & RPC", "Sharing & RPC"),
            Title = "RPC Privacy / PrintNightmare",
            RootCause = L(
                "Kebijakan keamanan Windows Update memblokir koneksi printer sharing RPC tanpa enkripsi privacy.",
                "Windows Update security policy blocks RPC shared printer connections without privacy encryption."),
            AutomatedAction = L(
                "Set RpcAuthnLevelPrivacyEnabled = 0 di Host & Client lalu restart Print Spooler.",
                "Set RpcAuthnLevelPrivacyEnabled = 0 on Host & Client and restart Print Spooler."),
            ActionKey = "FIX_RPC_SHARING"
        },
        new KnownErrorSolution
        {
            Code = "0x00000709",
            Category = L("Sharing & RPC", "Sharing & RPC"),
            Title = "Invalid Printer Name / RPC Error (Win 11 22H2+)",
            RootCause = L(
                "Windows 11 mengubah RPC printing dari Named Pipes ke RPC over TCP, atau izin registry Default Printer di HKCU terkunci.",
                "Windows 11 switched RPC printing from Named Pipes to RPC over TCP, or HKCU default printer registry key is locked."),
            AutomatedAction = L(
                "Aktifkan RpcUseNamedPipeProtocol = 1, RpcProtocols = 7, PointAndPrint, & reset kunci Default Printer.",
                "Enable RpcUseNamedPipeProtocol = 1, RpcProtocols = 7, PointAndPrint & reset Default Printer key."),
            ActionKey = "FIX_0709"
        },
        new KnownErrorSolution
        {
            Code = "0x00000bc4",
            Category = L("Sharing & RPC", "Sharing & RPC"),
            Title = "No Printers Were Found",
            RootCause = L(
                "Protokol RPC Named Pipe nonaktif di Windows 11 22H2+, atau layanan Network Discovery (FDResPub/SSDPSRV) & cache CSR bermasalah.",
                "RPC Named Pipes disabled on Win 11 22H2+, or Network Discovery services (FDResPub/fdPHost) & CSR cache are stale."),
            AutomatedAction = L(
                "Aktifkan RPC Named Pipe, nyalakan service Discovery (FDResPub/fdPHost), & bersihkan cache CSR.",
                "Enable RPC Named Pipe, start Discovery services (FDResPub/fdPHost) & clear CSR cache."),
            ActionKey = "FIX_0BC4"
        },
        new KnownErrorSolution
        {
            Code = "0x00000005",
            Category = L("Autentikasi", "Authentication"),
            Title = "Access is Denied",
            RootCause = L(
                "Blokir SMB Guest (Win 11 24H2), Point-and-Print dibatasi hanya Admin, kredensial lama nyangkut, atau izin folder spool rusak.",
                "SMB Guest blocked (Win 11 24H2), Point-and-Print restricted to Admins, stale credentials, or spool folder ACL broken."),
            AutomatedAction = L(
                "Aktifkan AllowInsecureGuestAuth = 1, PointAndPrint, perbaiki izin folder spool\\PRINTERS, & reset sesi SMB.",
                "Enable AllowInsecureGuestAuth = 1, PointAndPrint, repair spool\\PRINTERS ACL & reset SMB session."),
            ActionKey = "FIX_ACCESS_DENIED"
        },
        new KnownErrorSolution
        {
            Code = "0x0000052e",
            Category = L("Autentikasi", "Authentication"),
            Title = L("Logon Failure (Username / Password Salah)", "Logon Failure (Invalid Username / Password)"),
            RootCause = L(
                "Kredensial Windows Host yang tersimpan di Credential Manager salah atau kedaluwarsa.",
                "Saved Windows Host credentials in Credential Manager are incorrect or expired."),
            AutomatedAction = L(
                "Hapus kredensial lama di Credential Manager & sesi net use (masukkan ulang username/password di Tab Mode Client).",
                "Remove stale credentials & net use sessions (re-enter username/password in Client Mode tab)."),
            ActionKey = "FIX_LOGON_FAILURE"
        },
        new KnownErrorSolution
        {
            Code = "0x000006ba",
            Category = L("Jaringan & Service", "Network & Service"),
            Title = "RPC Server Unavailable",
            RootCause = L(
                "Service RPCSS/RpcEptMapper/Spooler mati, Port 135 diblokir Firewall, atau PC Host tidak dapat dijangkau.",
                "RPCSS/RpcEptMapper/Spooler service stopped, Port 135 blocked by Firewall, or Host PC unreachable."),
            AutomatedAction = L(
                "Nyalakan layanan RPCSS, RpcEptMapper, Spooler, buka Firewall Port 135/445, & flush DNS.",
                "Start RPCSS, RpcEptMapper, Spooler services, open Firewall Ports 135/445 & flush DNS."),
            ActionKey = "FIX_CORE_SERVICES"
        },
        new KnownErrorSolution
        {
            Code = "0x000006d9",
            Category = L("Jaringan & Service", "Network & Service"),
            Title = "No More Endpoints Available",
            RootCause = L(
                "Layanan Windows Defender Firewall (MpsSvc) atau RPC Endpoint Mapper (RpcEptMapper) dalam keadaan mati/disabled.",
                "Windows Defender Firewall (MpsSvc) or RPC Endpoint Mapper (RpcEptMapper) service is stopped/disabled."),
            AutomatedAction = L(
                "Aktifkan & nyalakan layanan MpsSvc (Windows Firewall), RpcEptMapper, dan Spooler.",
                "Enable & start MpsSvc (Windows Firewall), RpcEptMapper, and Spooler services."),
            ActionKey = "FIX_06D9"
        },
        new KnownErrorSolution
        {
            Code = "0x00000040",
            Category = L("Jaringan & Service", "Network & Service"),
            Title = "Network Name No Longer Available",
            RootCause = L(
                "SMB Signing Win 11 24H2 memutus sesi, cache NetBIOS/DNS basi, atau koneksi jaringan terputus sementara.",
                "Win 11 24H2 SMB Signing drops session, stale NetBIOS/DNS cache, or intermittent network link."),
            AutomatedAction = L(
                "Matikan SMB RequireSecuritySignature, aktifkan Guest Auth, flush DNS & NetBIOS cache.",
                "Disable SMB RequireSecuritySignature, enable Guest Auth, flush DNS & NetBIOS cache."),
            ActionKey = "FIX_NETWORK_SMB"
        },
        new KnownErrorSolution
        {
            Code = "0x00000035 / Error 53",
            Category = L("Jaringan & Service", "Network & Service"),
            Title = "Network Path Was Not Found",
            RootCause = L(
                "Profil jaringan masih Public, Firewall memblokir lintas subnet, atau service Workstation/Server (Lanman) mati.",
                "Network profile is set to Public, Firewall blocks cross-subnet access, or Workstation/Server service stopped."),
            AutomatedAction = L(
                "Ubah profil jaringan ke Private, nyalakan LanmanWorkstation & LanmanServer, buka Firewall, & flush DNS.",
                "Switch network profile to Private, start LanmanWorkstation & LanmanServer, open Firewall & flush DNS."),
            ActionKey = "FIX_NETWORK_SMB"
        },
        new KnownErrorSolution
        {
            Code = "0x00000002",
            Category = L("Driver & Spooler", "Driver & Spooler"),
            Title = "Cannot Find the File Specified",
            RootCause = L(
                "Cache registry Client Side Rendering (CSR) atau file antrean Spooler korup setelah update/restart.",
                "Corrupt Client Side Rendering (CSR) registry cache or stuck spool files after update/restart."),
            AutomatedAction = L(
                "Bersihkan file spool\\PRINTERS, hapus cache CSR korup, dan restart Print Spooler.",
                "Clear spool\\PRINTERS files, remove corrupt CSR registry cache & restart Print Spooler."),
            ActionKey = "FIX_DRIVER_CSR"
        },
        new KnownErrorSolution
        {
            Code = "0x0000007c / 0x0000007e",
            Category = L("Driver & Spooler", "Driver & Spooler"),
            Title = "Module / Driver Not Found (mscms.dll)",
            RootCause = L(
                "File sistem mscms.dll hilang dari folder driver spool\\drivers\\x64\\3\\ atau paket driver korup.",
                "System file mscms.dll is missing from spool\\drivers\\x64\\3\\ or printer driver package is corrupt."),
            AutomatedAction = L(
                "Salin ulang mscms.dll dari System32 ke folder driver spool, bersihkan cache CSR, & restart Spooler.",
                "Copy mscms.dll from System32 to spool driver folder, clean CSR cache & restart Spooler."),
            ActionKey = "FIX_DRIVER_CSR"
        },
        new KnownErrorSolution
        {
            Code = "0x000003e3",
            Category = L("Driver & Spooler", "Driver & Spooler"),
            Title = "I/O Operation Aborted",
            RootCause = L(
                "Antrean cetak hang, koneksi jaringan terputus saat kirim data, atau SNMP Status di port TCP/IP mengganggu komunikasi.",
                "Print queue hung, connection interrupted mid-job, or TCP/IP port SNMP Status causing communication abort."),
            AutomatedAction = L(
                "Bersihkan antrean macet, matikan SNMP Status pada semua port TCP/IP, dan restart Print Spooler.",
                "Clear stuck queue, disable SNMP Status on all TCP/IP ports & restart Print Spooler."),
            ActionKey = "FIX_IO_ABORTED"
        },
        new KnownErrorSolution
        {
            Code = "WSD Offline",
            Category = L("Printer LAN / Wi-Fi", "LAN / Wi-Fi Printer"),
            Title = L("Status Offline (Masalah Port WSD)", "Printer Offline (WSD Port Issue)"),
            RootCause = L(
                "Windows memasang printer LAN/Wi-Fi memakai port WSD dinamis yang sering menjadi Offline saat IP berubah atau PC restart.",
                "Windows installed the LAN/Wi-Fi printer on a dynamic WSD port that frequently goes Offline on IP change or reboot."),
            AutomatedAction = L(
                "Matikan SNMP Status di semua port TCP/IP & gunakan Tab 'Printer LAN / WSD / IPP' untuk konversi WSD → TCP/IP 9100.",
                "Disable SNMP on all TCP/IP ports & use 'LAN / WSD / IPP' tab to convert WSD → Standard TCP/IP Port 9100."),
            ActionKey = "FIX_DISABLE_SNMP"
        },
        new KnownErrorSolution
        {
            Code = "Timeout 9100 / LPR 515",
            Category = L("Printer LAN / Wi-Fi", "LAN / Wi-Fi Printer"),
            Title = "Connection Timeout (Port 9100 / LPR 515)",
            RootCause = L(
                "IP printer berubah (DHCP), SNMP Status Enabled menyebabkan timeout palsu, atau printer hanya mendukung LPR 515.",
                "Printer IP changed via DHCP, SNMP Status Enabled causes false timeouts, or device only supports LPR 515."),
            AutomatedAction = L(
                "Matikan SNMP Status di semua port TCP/IP & uji konektivitas Port 9100 / 515 di Tab 'Printer LAN / WSD / IPP'.",
                "Disable SNMP on all TCP/IP ports & test Port 9100 / 515 connectivity in 'LAN / WSD / IPP' tab."),
            ActionKey = "FIX_DISABLE_SNMP"
        },
        new KnownErrorSolution
        {
            Code = "IPP / CUPS 401/403/404",
            Category = L("Printer LAN / Wi-Fi", "LAN / Wi-Fi Printer"),
            Title = "IPP / CUPS HTTP Error (401, 403, 404)",
            RootCause = L(
                "401 = butuh login CUPS; 403 = IP diblokir cupsd.conf; 404 = path /printers/NamaQueue salah.",
                "401 = CUPS auth required; 403 = IP blocked by cupsd.conf; 404 = wrong /printers/QueueName path."),
            AutomatedAction = L(
                "Gunakan Tab 'Printer LAN / WSD / IPP' untuk menguji langsung endpoint Port 631 & melihat kode HTTP persisnya.",
                "Use 'LAN / WSD / IPP' tab to directly probe Port 631 and inspect the exact HTTP status code."),
            ActionKey = "INFO_OPEN_LAN_TAB"
        }
    };

    public async Task<List<DiagnosticItem>> ScanClientAsync(string targetIp, string shareName, Action<string> log)
    {
        var results = new List<DiagnosticItem>();
        var os = SystemHelper.GetOsEnvironmentInfo();

        log($"Memulai diagnosis menyeluruh Mode Client ({os.WindowsName})...");

        results.Add(new DiagnosticItem
        {
            Category = "Sistem",
            CheckName = "Versi OS & Hak Akses",
            Status = os.IsAdministrator ? DiagnosticStatus.Ok : DiagnosticStatus.Warning,
            Detail = $"{os.WindowsName} | Admin: {(os.IsAdministrator ? "Ya" : "Tidak")} | IP Lokal: {os.PrimaryIp}",
            Recommendation = os.IsAdministrator ? "Siap melakukan perbaikan." : "Jalankan ulang sebagai Administrator agar semua perbaikan berfungsi."
        });

        // 1. Network Profile
        log("Memeriksa profil jaringan Windows...");
        var netProfiles = await GetPublicNetworkProfilesAsync();
        results.Add(new DiagnosticItem
        {
            Category = "Jaringan",
            CheckName = "Profil Jaringan (Private/Public)",
            Status = netProfiles.Count == 0 ? DiagnosticStatus.Ok : DiagnosticStatus.Error,
            Detail = netProfiles.Count == 0
                ? "Semua koneksi aktif sudah Private / Domain."
                : $"Profil masih Public pada: {string.Join(", ", netProfiles)} (penyebab 0x00000035).",
            Recommendation = netProfiles.Count == 0 ? "-" : "Ubah ke Private agar printer sharing tidak diblokir."
        });

        // 2. Target IP checks
        if (!string.IsNullOrWhiteSpace(targetIp))
        {
            var ip = targetIp.Trim();

            bool sameSubnet = os.LocalIpv4Addresses.Any(local => IsLikelySameClassC(local, ip));
            if (!sameSubnet && os.LocalIpv4Addresses.Count > 0)
            {
                results.Add(new DiagnosticItem
                {
                    Category = "Jaringan",
                    CheckName = "Kecocokan Subnet IP",
                    Status = DiagnosticStatus.Warning,
                    Detail = $"IP Lokal ({os.PrimaryIp}) berbeda segmen dengan Server ({ip}).",
                    Recommendation = "Jika beda subnet/VLAN, pastikan Mode Server sudah membuka Firewall lintas subnet & router mengizinkan routing."
                });
            }

            log($"Menguji Ping & Port (445, 135, 9100, 515, 631) ke {ip}...");
            var ping = await SystemHelper.TestPingAsync(ip);
            results.Add(new DiagnosticItem
            {
                Category = "Jaringan",
                CheckName = $"Ping ke {ip}",
                Status = ping.Success ? DiagnosticStatus.Ok : DiagnosticStatus.Error,
                Detail = ping.Success ? $"Terhubung ({ping.RoundtripMs} ms)" : $"Gagal ({ping.StatusText})",
                Recommendation = ping.Success ? "-" : "Cek kabel/Wi-Fi, matikan VPN/AP Isolation, atau buka ICMP Firewall Host."
            });

            var port445 = await SystemHelper.TestTcpPortAsync(ip, 445);
            var port135 = await SystemHelper.TestTcpPortAsync(ip, 135);
            var port9100 = await SystemHelper.TestTcpPortAsync(ip, 9100, 1500);
            var port515 = await SystemHelper.TestTcpPortAsync(ip, 515, 1200);
            var port631 = await SystemHelper.TestTcpPortAsync(ip, 631, 1200);

            results.Add(new DiagnosticItem
            {
                Category = "Jaringan",
                CheckName = "Port 445 (SMB) & 135 (RPC)",
                Status = (port445 && port135) ? DiagnosticStatus.Ok : (port9100 || port515 || port631 ? DiagnosticStatus.Info : DiagnosticStatus.Error),
                Detail = $"SMB 445: {(port445 ? "Buka" : "Tutup")} | RPC 135: {(port135 ? "Buka" : "Tutup")} | LAN 9100: {(port9100 ? "Buka" : "Tutup")} | LPR 515: {(port515 ? "Buka" : "Tutup")} | IPP 631: {(port631 ? "Buka" : "Tutup")}",
                Recommendation = (port445 && port135)
                    ? "-"
                    : (port9100 || port515 || port631
                        ? "Target merespons port Printer LAN/IPP — gunakan Tab 'Printer LAN / Wi-Fi'."
                        : "Jalankan Mode Server di PC Host untuk membuka Firewall lintas subnet (mengatasi 0x00000035 & 0x000006ba).")
            });
        }
        else
        {
            results.Add(new DiagnosticItem
            {
                Category = "Jaringan",
                CheckName = "Target IP Server / Printer",
                Status = DiagnosticStatus.Info,
                Detail = "IP belum diisi — pengecekan Ping & Port dilewati.",
                Recommendation = "Isi IP PC Server lalu klik Scan ulang untuk diagnosis jaringan lengkap."
            });
        }

        // 3. Core Services (fixes 0x000006ba, 0x000006d9, 0x00000035, 0x00000bc4)
        log("Memeriksa layanan inti Windows (Spooler, RPC, Firewall MpsSvc, SMB, Discovery)...");
        await AddCoreServicesCheckAsync(results, isServer: false);

        var stuckCount = SystemHelper.GetStuckSpoolFileCount();
        results.Add(new DiagnosticItem
        {
            Category = "Spooler",
            CheckName = "File Antrean Macet (0x00000002 / 0x000003e3)",
            Status = stuckCount > 0 ? DiagnosticStatus.Warning : DiagnosticStatus.Ok,
            Detail = stuckCount >= 0 ? $"{stuckCount} file antrean tersisa di spool\\PRINTERS." : "Tidak dapat membaca folder spool.",
            Recommendation = stuckCount > 0 ? "Bersihkan antrean macet & restart Spooler." : "-"
        });

        // 4. Driver mscms.dll check (0x0000007e / 0x0000007c)
        bool hasMscms = SystemHelper.IsMscmsPresentInDriverCache();
        results.Add(new DiagnosticItem
        {
            Category = "Driver",
            CheckName = "Modul Driver mscms.dll (0x0000007e)",
            Status = hasMscms ? DiagnosticStatus.Ok : DiagnosticStatus.Warning,
            Detail = hasMscms ? "mscms.dll tersedia di spool\\drivers\\x64\\3\\." : "mscms.dll belum ada di folder spool\\drivers\\x64\\3\\ (sering memicu 0x0000007e).",
            Recommendation = hasMscms ? "-" : "Klik 'Perbaiki & Sambungkan' atau 'Fix Driver & CSR' untuk menyalin otomatis dari System32."
        });

        // 5. Client Registry checks (0x0000011b, 0x00000709, 0x00000bc4, 0x00000005, 0x00000040)
        log("Memeriksa kebijakan Registry RPC, Point-and-Print, & SMB...");
        AddRegistryCheck(results, "Registry", "RpcUseNamedPipeProtocol (0x00000709 / 0x00000bc4)",
            @"SOFTWARE\Policies\Microsoft\Windows NT\Printers\RPC", "RpcUseNamedPipeProtocol", 1,
            os.IsWindows11 ? DiagnosticStatus.Error : DiagnosticStatus.Warning,
            "Wajib bernilai 1 di Windows 11 untuk mengatasi 0x00000709 dan 0x00000bc4.");

        AddRegistryCheck(results, "Registry", "RpcAuthnLevelPrivacyEnabled (0x0000011b)",
            @"SYSTEM\CurrentControlSet\Control\Print", "RpcAuthnLevelPrivacyEnabled", 0,
            DiagnosticStatus.Warning,
            "Set ke 0 untuk mencegah error 0x0000011b (PrintNightmare).");

        AddRegistryCheck(results, "Registry", "AllowInsecureGuestAuth (0x00000005 / 0x00000040)",
            @"SYSTEM\CurrentControlSet\Services\LanmanWorkstation\Parameters", "AllowInsecureGuestAuth", 1,
            os.IsWindows11_24H2OrNewer ? DiagnosticStatus.Error : DiagnosticStatus.Warning,
            "Diperlukan untuk akses printer sharing tanpa password (terutama Win 11 24H2).");

        AddRegistryCheck(results, "Registry", "SMB Client RequireSecuritySignature (0x00000040)",
            @"SYSTEM\CurrentControlSet\Services\LanmanWorkstation\Parameters", "RequireSecuritySignature", 0,
            os.IsWindows11_24H2OrNewer ? DiagnosticStatus.Warning : DiagnosticStatus.Info,
            "Set ke 0 agar Win 11 24H2 tidak memutus sesi SMB lama.");

        AddRegistryCheck(results, "Registry", "PointAndPrint RestrictDriverInstall (0x00000005)",
            @"SOFTWARE\Policies\Microsoft\Windows NT\Printers\PointAndPrint", "RestrictDriverInstallationToAdministrators", 0,
            DiagnosticStatus.Info,
            "Set ke 0 untuk mencegah 'Access Denied (0x00000005)' saat menarik driver dari Host.");

        // 6. WSD & SNMP checks
        var printers = await GetPrintersAsync();
        var wsdPrinters = printers.Where(p => p.IsWsdPort).ToList();
        if (wsdPrinters.Count > 0)
        {
            results.Add(new DiagnosticItem
            {
                Category = "Port LAN",
                CheckName = "Deteksi Port WSD (Sering Offline)",
                Status = DiagnosticStatus.Warning,
                Detail = $"{wsdPrinters.Count} printer memakai Port WSD: {string.Join(", ", wsdPrinters.Select(w => w.Name))}",
                Recommendation = "Buka Tab 'Printer LAN / Wi-Fi' lalu konversi ke Standard TCP/IP Port (9100) agar tidak Offline."
            });
        }

        // 7. Target printer status
        if (!string.IsNullOrWhiteSpace(shareName))
        {
            var match = printers.FirstOrDefault(p =>
                p.Name.Contains(shareName.Trim(), StringComparison.OrdinalIgnoreCase) ||
                p.PortName.Contains(shareName.Trim(), StringComparison.OrdinalIgnoreCase));

            if (match == null)
            {
                results.Add(new DiagnosticItem
                {
                    Category = "Printer",
                    CheckName = $"Status Printer '{shareName}'",
                    Status = DiagnosticStatus.Error,
                    Detail = "Printer belum terdaftar / hilang dari sistem.",
                    Recommendation = "Klik 'Perbaiki & Sambungkan' atau 'Pasang via Local Port (Anti-Hilang)'."
                });
            }
            else
            {
                bool isLocalPort = match.PortName.StartsWith(@"\\", StringComparison.OrdinalIgnoreCase);
                results.Add(new DiagnosticItem
                {
                    Category = "Printer",
                    CheckName = $"Status Printer '{match.Name}'",
                    Status = match.Status.Contains("Error", StringComparison.OrdinalIgnoreCase) ||
                             match.Status.Contains("Offline", StringComparison.OrdinalIgnoreCase)
                        ? DiagnosticStatus.Warning
                        : DiagnosticStatus.Ok,
                    Detail = $"Terdaftar | Status: {match.Status} | Port: {match.PortName} ({(isLocalPort ? "Local Port Anti-Hilang" : "Koneksi SMB")})",
                    Recommendation = isLocalPort ? "-" : "Jika hilang saat restart Spooler, gunakan Local Port atau Auto-Reconnect."
                });
            }
        }

        bool taskInstalled = await IsAutoReconnectTaskInstalledAsync();
        results.Add(new DiagnosticItem
        {
            Category = "Stabilitas",
            CheckName = "Task Auto-Reconnect Saat Spooler Restart",
            Status = taskInstalled ? DiagnosticStatus.Ok : DiagnosticStatus.Info,
            Detail = taskInstalled ? "Aktif (AutoReconnectPrinterJaringan)" : "Belum terpasang",
            Recommendation = taskInstalled ? "-" : "Opsional: pasang agar printer otomatis tersambung ulang jika hilang."
        });

        log("Diagnosis Mode Client selesai.");
        return results;
    }

    public async Task<List<DiagnosticItem>> ScanServerAsync(Action<string> log)
    {
        var results = new List<DiagnosticItem>();
        var os = SystemHelper.GetOsEnvironmentInfo();

        log($"Memulai diagnosis Mode Server / Host ({os.WindowsName})...");

        results.Add(new DiagnosticItem
        {
            Category = "Host",
            CheckName = "Sistem Host & Alamat IP",
            Status = os.LocalIpv4Addresses.Count > 0 ? DiagnosticStatus.Ok : DiagnosticStatus.Error,
            Detail = $"{os.WindowsName} | IP: {string.Join(", ", os.LocalIpv4Addresses)}",
            Recommendation = os.LocalIpv4Addresses.Count > 0
                ? "Gunakan IP ini pada Mode Client di PC lain."
                : "Pastikan PC Host terhubung ke jaringan LAN/Wi-Fi."
        });

        var pubProfiles = await GetPublicNetworkProfilesAsync();
        results.Add(new DiagnosticItem
        {
            Category = "Jaringan",
            CheckName = "Profil Jaringan Host",
            Status = pubProfiles.Count == 0 ? DiagnosticStatus.Ok : DiagnosticStatus.Error,
            Detail = pubProfiles.Count == 0 ? "Sudah Private / Domain." : $"Masih Public pada: {string.Join(", ", pubProfiles)}",
            Recommendation = pubProfiles.Count == 0 ? "-" : "Ubah ke Private agar PC Client bisa mengakses printer ini."
        });

        log("Memeriksa layanan inti Server (Spooler, RPC, Firewall MpsSvc, LanmanServer, FDResPub)...");
        await AddCoreServicesCheckAsync(results, isServer: true);

        log("Memeriksa Firewall File & Printer Sharing...");
        var fwCheck = await CheckServerFirewallAsync();
        results.Add(new DiagnosticItem
        {
            Category = "Firewall",
            CheckName = "File & Printer Sharing (Lintas Subnet)",
            Status = fwCheck.AllGood ? DiagnosticStatus.Ok : DiagnosticStatus.Error,
            Detail = fwCheck.Summary,
            Recommendation = fwCheck.AllGood ? "-" : "Klik 'Perbaiki Semua Konfigurasi Host' untuk membuka Firewall & RemoteAddress=Any."
        });

        log("Memeriksa protokol SMB2 & Registry Host...");
        var smb2Res = await SystemHelper.RunPowerShellAsync("(Get-SmbServerConfiguration -ErrorAction SilentlyContinue).EnableSMB2Protocol", 10000);
        bool smb2On = smb2Res.StandardOutput.Contains("True", StringComparison.OrdinalIgnoreCase);
        results.Add(new DiagnosticItem
        {
            Category = "SMB Server",
            CheckName = "Protokol SMB2 Server (0x00000040 / 0x00000035)",
            Status = smb2On ? DiagnosticStatus.Ok : DiagnosticStatus.Error,
            Detail = smb2On ? "SMB2 aktif." : "SMB2 nonaktif atau tidak terbaca.",
            Recommendation = smb2On ? "-" : "Aktifkan SMB2 via Perbaiki Semua Konfigurasi Host."
        });

        AddRegistryCheck(results, "Registry", "RpcAuthnLevelPrivacyEnabled (0x0000011b)",
            @"SYSTEM\CurrentControlSet\Control\Print", "RpcAuthnLevelPrivacyEnabled", 0,
            DiagnosticStatus.Warning,
            "Set ke 0 agar PC Client (Win 10/11) tidak terkena error 0x0000011b.");

        if (os.IsWindows11)
        {
            AddRegistryCheck(results, "Registry", "Host Win 11: RpcUseNamedPipeProtocol (0x00000709/0bc4)",
                @"SOFTWARE\Policies\Microsoft\Windows NT\Printers\RPC", "RpcUseNamedPipeProtocol", 1,
                DiagnosticStatus.Error,
                "Khusus Host Windows 11: wajib 1 agar PC Client Windows 10 dapat terhubung.");

            AddRegistryCheck(results, "Registry", "Host Win 11: SMB Server RequireSecuritySignature",
                @"SYSTEM\CurrentControlSet\Services\LanmanServer\Parameters", "RequireSecuritySignature", 0,
                DiagnosticStatus.Warning,
                "Set ke 0 agar Client lama tidak ditolak SMB Signing Host Windows 11.");
        }

        var stuckCount = SystemHelper.GetStuckSpoolFileCount();
        results.Add(new DiagnosticItem
        {
            Category = "Spooler",
            CheckName = "Antrean Macet Host (spool\\PRINTERS)",
            Status = stuckCount <= 0 ? DiagnosticStatus.Ok : DiagnosticStatus.Warning,
            Detail = $"File antrean tersisa: {(stuckCount >= 0 ? stuckCount : 0)}",
            Recommendation = stuckCount <= 0 ? "-" : "Bersihkan antrean & restart Spooler Host."
        });

        var printers = await GetPrintersAsync();
        var shared = printers.Where(p => p.Shared).ToList();
        results.Add(new DiagnosticItem
        {
            Category = "Printer",
            CheckName = "Printer yang Dibagikan (Shared)",
            Status = shared.Count > 0 ? DiagnosticStatus.Ok : DiagnosticStatus.Warning,
            Detail = shared.Count > 0
                ? $"{shared.Count} printer aktif di-share: {string.Join(", ", shared.Select(s => s.ShareName))}"
                : "Belum ada printer yang di-share di PC Host ini.",
            Recommendation = shared.Count > 0 ? "-" : "Pilih printer lokal lalu klik 'Aktifkan Share Printer'."
        });

        log("Diagnosis Mode Server selesai.");
        return results;
    }

    public async Task<List<DiagnosticItem>> ScanLanAndIppAsync(string printerIp, string ippPath, Action<string> log)
    {
        var results = new List<DiagnosticItem>();
        log("Memulai diagnosis Printer LAN / Wi-Fi (WSD, Port 9100, LPR 515, IPP/CUPS 631)...");

        // 1. Check installed WSD printers & SNMP-enabled TCP/IP ports on local PC
        var printers = await GetPrintersAsync();
        var wsdList = printers.Where(p => p.IsWsdPort).ToList();
        results.Add(new DiagnosticItem
        {
            Category = "Port WSD",
            CheckName = "Printer Memakai Port WSD (Sering Offline)",
            Status = wsdList.Count == 0 ? DiagnosticStatus.Ok : DiagnosticStatus.Error,
            Detail = wsdList.Count == 0
                ? "Tidak ada printer yang memakai Port WSD."
                : $"{wsdList.Count} printer memakai Port WSD: {string.Join(", ", wsdList.Select(w => $"{w.Name} ({w.PortName})"))}",
            Recommendation = wsdList.Count == 0
                ? "-"
                : "Pilih printer WSD di panel Konversi lalu klik 'Konversi WSD -> TCP/IP (9100)'."
        });

        var snmpPorts = await GetSnmpEnabledTcpIpPortsAsync();
        results.Add(new DiagnosticItem
        {
            Category = "Port TCP/IP",
            CheckName = "SNMP Status pada Port TCP/IP (Offline/Timeout)",
            Status = snmpPorts.Count == 0 ? DiagnosticStatus.Ok : DiagnosticStatus.Warning,
            Detail = snmpPorts.Count == 0
                ? "Semua port Standard TCP/IP sudah menonaktifkan SNMP Status."
                : $"SNMP aktif pada {snmpPorts.Count} port: {string.Join(", ", snmpPorts)}",
            Recommendation = snmpPorts.Count == 0
                ? "-"
                : "Klik 'Matikan SNMP di Semua Port TCP/IP' untuk mencegah Status Offline & Timeout/0x000003e3."
        });

        if (string.IsNullOrWhiteSpace(printerIp))
        {
            results.Add(new DiagnosticItem
            {
                Category = "Jaringan LAN",
                CheckName = "IP Printer LAN / Server CUPS",
                Status = DiagnosticStatus.Info,
                Detail = "IP belum diisi — tes Port 9100, LPR 515, & IPP 631 dilewati.",
                Recommendation = "Masukkan IP Printer LAN/Wi-Fi atau Server CUPS lalu klik 'Scan Printer LAN & IPP'."
            });
            return results;
        }

        var ip = printerIp.Trim();

        log($"Menguji Ping ke Printer LAN {ip}...");
        var ping = await SystemHelper.TestPingAsync(ip);
        results.Add(new DiagnosticItem
        {
            Category = "Jaringan LAN",
            CheckName = $"Ping ke {ip}",
            Status = ping.Success ? DiagnosticStatus.Ok : DiagnosticStatus.Error,
            Detail = ping.Success ? $"Terhubung ({ping.RoundtripMs} ms)" : $"Timeout / Tidak dapat dijangkau ({ping.StatusText})",
            Recommendation = ping.Success ? "-" : "Pastikan printer menyala, IP statis benar (cek halaman konfigurasi printer), dan 1 jaringan."
        });

        log($"Menguji Port RAW 9100, LPR 515, dan IPP/CUPS 631 pada {ip}...");
        var p9100 = await SystemHelper.TestTcpPortAsync(ip, 9100);
        var p515 = await SystemHelper.TestTcpPortAsync(ip, 515);
        var p631 = await SystemHelper.TestTcpPortAsync(ip, 631);

        results.Add(new DiagnosticItem
        {
            Category = "Port RAW",
            CheckName = "Port 9100 (JetDirect / RAW Printing)",
            Status = p9100 ? DiagnosticStatus.Ok : DiagnosticStatus.Warning,
            Detail = p9100 ? "Port 9100 TERBUKA — siap untuk Standard TCP/IP Port (RAW)." : "Port 9100 tertutup / Connection Timeout.",
            Recommendation = p9100
                ? "Gunakan protokol RAW Port 9100 untuk kestabilan terbaik."
                : "Cek apakah Raw/Port 9100 diaktifkan di web setting printer, atau coba protokol LPR 515 / IPP 631."
        });

        results.Add(new DiagnosticItem
        {
            Category = "Port LPR",
            CheckName = "Port 515 (LPR / LPD Protocol)",
            Status = p515 ? DiagnosticStatus.Ok : DiagnosticStatus.Info,
            Detail = p515 ? "Port 515 TERBUKA — mendukung pencetakan LPR/LPD." : "Port 515 tertutup / Timeout.",
            Recommendation = p515 ? "Jika Port 9100 gagal, Anda dapat memasang printer via LPR Port 515." : "Tidak masalah jika Port 9100 sudah terbuka."
        });

        if (p631)
        {
            log($"Port 631 terbuka — menguji HTTP/IPP endpoint pada {ip}:631/{ippPath}...");
            var probe = await SystemHelper.ProbeIppEndpointAsync(ip, ippPath);
            DiagnosticStatus ippStatus = probe.StatusCode switch
            {
                >= 200 and < 300 => DiagnosticStatus.Ok,
                426 => DiagnosticStatus.Warning,
                401 or 403 or 404 => DiagnosticStatus.Error,
                _ => DiagnosticStatus.Warning
            };

            string ippHint = probe.StatusCode switch
            {
                200 => "Server IPP/CUPS merespons normal (200 OK).",
                401 => "Error 401 (Unauthorized): Server IPP/CUPS meminta username & password autentikasi.",
                403 => "Error 403 (Forbidden): IP PC ini diblokir oleh server CUPS (cek 'Allow @LOCAL' di /etc/cups/cupsd.conf).",
                404 => "Error 404 (Not Found): Path / nama antrean printer salah (pastikan format 'printers/NamaQueue' sesuai server CUPS).",
                426 => "HTTP 426 (Upgrade Required): Server CUPS mewajibkan HTTPS (IPPS) — gunakan https://IP:631/...",
                _ => "Cek pengaturan IPP/CUPS pada perangkat/server target."
            };

            results.Add(new DiagnosticItem
            {
                Category = "IPP / CUPS",
                CheckName = "Port 631 & Status HTTP IPP/CUPS",
                Status = ippStatus,
                Detail = probe.Detail,
                Recommendation = ippHint
            });
        }
        else
        {
            results.Add(new DiagnosticItem
            {
                Category = "IPP / CUPS",
                CheckName = "Port 631 (IPP / CUPS)",
                Status = DiagnosticStatus.Info,
                Detail = "Port 631 tertutup / tidak aktif pada perangkat ini.",
                Recommendation = "Jika perangkat adalah server CUPS/AirPrint, pastikan IPP diaktifkan dan Port 631 dibuka di firewall."
            });
        }

        log("Diagnosis Printer LAN / Wi-Fi & IPP selesai.");
        return results;
    }

    public async Task<List<PrinterInfo>> GetPrintersAsync()
    {
        const string ps = """
            $list = @(Get-Printer -ErrorAction SilentlyContinue | ForEach-Object {
                [PSCustomObject]@{
                    Name       = [string]$_.Name
                    DriverName = [string]$_.DriverName
                    PortName   = [string]$_.PortName
                    Shared     = [bool]$_.Shared
                    ShareName  = [string]$_.ShareName
                    Status     = [string]$_.PrinterStatus
                }
            })
            if ($list.Count -eq 0) { '[]' } else { ConvertTo-Json -InputObject $list -Depth 3 -Compress }
            """;

        var res = await SystemHelper.RunPowerShellAsync(ps, 15000);
        if (string.IsNullOrWhiteSpace(res.StandardOutput)) return new List<PrinterInfo>();

        try
        {
            return JsonSerializer.Deserialize<List<PrinterInfo>>(res.StandardOutput, JsonOpts) ?? new List<PrinterInfo>();
        }
        catch
        {
            return new List<PrinterInfo>();
        }
    }

    public async Task<List<string>> GetInstalledDriversAsync()
    {
        const string ps = """
            $d = @(Get-PrinterDriver -ErrorAction SilentlyContinue | Sort-Object Name | Select-Object -ExpandProperty Name -Unique)
            if ($d.Count -eq 0) { '[]' } else { ConvertTo-Json -InputObject $d -Compress }
            """;

        var res = await SystemHelper.RunPowerShellAsync(ps, 15000);
        if (string.IsNullOrWhiteSpace(res.StandardOutput)) return new List<string>();

        try
        {
            return JsonSerializer.Deserialize<List<string>>(res.StandardOutput, JsonOpts) ?? new List<string>();
        }
        catch
        {
            return new List<string>();
        }
    }

    public async Task<List<EventLogEntryInfo>> GetPrinterEventLogsAsync(int maxEvents = 25)
    {
        var ps = $$"""
            $events = @()
            try {
                $e1 = Get-WinEvent -LogName 'Microsoft-Windows-PrintService/Admin' -MaxEvents {{maxEvents}} -ErrorAction SilentlyContinue
                if ($e1) { $events += $e1 }
            } catch {}
            try {
                $e2 = Get-WinEvent -FilterHashtable @{ LogName='System'; ProviderName='Service Control Manager'; Id=7031,7034,7036 } -MaxEvents 40 -ErrorAction SilentlyContinue |
                    Where-Object { $_.Message -match 'Print Spooler|Spooler' } | Select-Object -First 10
                if ($e2) { $events += $e2 }
            } catch {}
            $out = @($events | Sort-Object TimeCreated -Descending | Select-Object -First {{maxEvents}} | ForEach-Object {
                [PSCustomObject]@{
                    TimeCreated = $_.TimeCreated.ToString('dd/MM/yyyy HH:mm:ss')
                    Source      = [string]$_.ProviderName
                    EventId     = [int]$_.Id
                    Level       = [string]$_.LevelDisplayName
                    Message     = ([string]$_.Message -replace '\r?\n', ' ').Trim()
                }
            })
            if ($out.Count -eq 0) { '[]' } else { ConvertTo-Json -InputObject $out -Depth 3 -Compress }
            """;

        var res = await SystemHelper.RunPowerShellAsync(ps, 20000);
        if (string.IsNullOrWhiteSpace(res.StandardOutput)) return new List<EventLogEntryInfo>();

        try
        {
            var list = JsonSerializer.Deserialize<List<EventLogEntryInfo>>(res.StandardOutput, JsonOpts) ?? new List<EventLogEntryInfo>();
            foreach (var ev in list)
            {
                ev.FriendlyHint = TranslateEventHint(ev);
            }
            return list;
        }
        catch
        {
            return new List<EventLogEntryInfo>();
        }
    }

    public async Task<bool> IsAutoReconnectTaskInstalledAsync()
    {
        var res = await SystemHelper.RunCommandAsync("schtasks.exe", "/query /tn \"AutoReconnectPrinterJaringan\"", 8000);
        return res.ExitCode == 0;
    }

    private static async Task AddCoreServicesCheckAsync(List<DiagnosticItem> results, bool isServer)
    {
        var services = isServer
            ? new[]
            {
                ("Spooler", "Print Spooler"),
                ("RpcSs", "RPC Service (0x000006ba)"),
                ("RpcEptMapper", "RPC Endpoint Mapper (0x000006d9)"),
                ("MpsSvc", "Windows Firewall Service (0x000006d9)"),
                ("LanmanServer", "Server SMB Host (0x00000035)"),
                ("FDResPub", "Function Discovery Publication (0x00000bc4)")
            }
            : new[]
            {
                ("Spooler", "Print Spooler"),
                ("RpcSs", "RPC Service (0x000006ba)"),
                ("RpcEptMapper", "RPC Endpoint Mapper (0x000006d9)"),
                ("MpsSvc", "Windows Firewall Service (0x000006d9)"),
                ("LanmanWorkstation", "Workstation SMB Client (0x00000035)"),
                ("fdPHost", "Function Discovery Host (0x00000bc4)")
            };

        var stopped = new List<string>();
        foreach (var (svc, label) in services)
        {
            var state = await SystemHelper.GetServiceStateAsync(svc);
            if (!string.Equals(state, "Running", StringComparison.OrdinalIgnoreCase))
            {
                stopped.Add($"{label} [{svc}={state}]");
            }
        }

        results.Add(new DiagnosticItem
        {
            Category = "Service",
            CheckName = "Layanan Inti (Spooler, RPC, MpsSvc, SMB)",
            Status = stopped.Count == 0 ? DiagnosticStatus.Ok : DiagnosticStatus.Error,
            Detail = stopped.Count == 0
                ? "Semua layanan inti pencetakan & RPC berjalan normal."
                : $"Layanan tidak aktif: {string.Join("; ", stopped)}",
            Recommendation = stopped.Count == 0
                ? "-"
                : "Klik Perbaiki Otomatis untuk mengaktifkan kembali service yang mati (mengatasi 0x000006ba, 0x000006d9, 0x00000035)."
        });
    }

    private static Task<List<string>> GetSnmpEnabledTcpIpPortsAsync()
    {
        return Task.Run(() =>
        {
            var list = new List<string>();
            try
            {
                using var baseKey = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64);
                using var portsKey = baseKey.OpenSubKey(@"SYSTEM\CurrentControlSet\Control\Print\Monitors\Standard TCP/IP Port\Ports", false);
                if (portsKey == null) return list;

                foreach (var portName in portsKey.GetSubKeyNames())
                {
                    using var pKey = portsKey.OpenSubKey(portName, false);
                    var snmp = pKey?.GetValue("SNMP Enabled");
                    if (snmp != null && Convert.ToInt32(snmp) == 1)
                    {
                        list.Add(portName);
                    }
                }
            }
            catch { }
            return list;
        });
    }

    private static async Task<List<string>> GetPublicNetworkProfilesAsync()
    {
        const string ps = """
            $p = @(Get-NetConnectionProfile -ErrorAction SilentlyContinue | Where-Object { $_.NetworkCategory -eq 'Public' } | Select-Object -ExpandProperty InterfaceAlias)
            if ($p.Count -eq 0) { '[]' } else { ConvertTo-Json -InputObject $p -Compress }
            """;

        var res = await SystemHelper.RunPowerShellAsync(ps, 12000);
        if (string.IsNullOrWhiteSpace(res.StandardOutput)) return new List<string>();
        try
        {
            return JsonSerializer.Deserialize<List<string>>(res.StandardOutput, JsonOpts) ?? new List<string>();
        }
        catch
        {
            return new List<string>();
        }
    }

    private static async Task<(bool AllGood, string Summary)> CheckServerFirewallAsync()
    {
        const string ps = """
            $rules = @(Get-NetFirewallRule -Name 'FPS-SMB-In-TCP','FPS-SpoolSvc-In-TCP','FPS-NB_Session-In-TCP' -ErrorAction SilentlyContinue)
            if ($rules.Count -eq 0) {
                Write-Output 'NO_RULES'
                exit 0
            }
            $disabled = @($rules | Where-Object { $_.Enabled -ne 'True' }).Count
            $localOnly = 0
            foreach ($r in $rules) {
                $af = $r | Get-NetFirewallAddressFilter -ErrorAction SilentlyContinue
                if ($af -and ($af.RemoteAddress -contains 'LocalSubnet') -and ($af.RemoteAddress -notcontains 'Any')) {
                    $localOnly++
                }
            }
            Write-Output ("OK:" + $rules.Count + ";DISABLED:" + $disabled + ";LOCALONLY:" + $localOnly)
            """;

        var res = await SystemHelper.RunPowerShellAsync(ps, 15000);
        var outText = res.StandardOutput;
        if (outText.Contains("NO_RULES"))
            return (false, "Aturan bawaan File & Printer Sharing tidak ditemukan.");

        if (outText.StartsWith("OK:"))
        {
            int disabled = ExtractInt(outText, "DISABLED:");
            int localOnly = ExtractInt(outText, "LOCALONLY:");
            if (disabled == 0 && localOnly == 0)
                return (true, "Firewall File & Printer Sharing aktif dan mengizinkan semua subnet.");
            return (false, $"Aturan nonaktif: {disabled}, Terbatas hanya LocalSubnet: {localOnly}.");
        }

        return (false, "Tidak dapat memverifikasi status Firewall.");
    }

    private static int ExtractInt(string text, string key)
    {
        int idx = text.IndexOf(key, StringComparison.OrdinalIgnoreCase);
        if (idx < 0) return 0;
        var rest = text[(idx + key.Length)..];
        var num = new string(rest.TakeWhile(char.IsDigit).ToArray());
        return int.TryParse(num, out int val) ? val : 0;
    }

    private static void AddRegistryCheck(
        List<DiagnosticItem> results,
        string category,
        string checkName,
        string subKey,
        string valueName,
        int expectedValue,
        DiagnosticStatus mismatchSeverity,
        string recommendation)
    {
        var current = SystemHelper.ReadDwordRegistry(RegistryHive.LocalMachine, subKey, valueName);
        bool matches = current.HasValue && current.Value == expectedValue;
        results.Add(new DiagnosticItem
        {
            Category = category,
            CheckName = checkName,
            Status = matches ? DiagnosticStatus.Ok : mismatchSeverity,
            Detail = current.HasValue
                ? $"Nilai saat ini: {current.Value} (Disarankan: {expectedValue})"
                : $"Belum diatur (Disarankan: {expectedValue})",
            Recommendation = matches ? "-" : recommendation
        });
    }

    private static bool IsLikelySameClassC(string ip1, string ip2)
    {
        var a = ip1.Split('.');
        var b = ip2.Split('.');
        return a.Length == 4 && b.Length == 4 && a[0] == b[0] && a[1] == b[1] && a[2] == b[2];
    }

    private static string TranslateEventHint(EventLogEntryInfo ev)
    {
        var msg = ev.Message ?? string.Empty;
        if (msg.Contains("0x0000011b", StringComparison.OrdinalIgnoreCase))
            return L("0x0000011b (RPC Privacy) → Set RpcAuthnLevelPrivacyEnabled = 0 di Host & Client.",
                "0x0000011b (RPC Privacy) → Set RpcAuthnLevelPrivacyEnabled = 0 on Host & Client.");
        if (msg.Contains("0x00000709", StringComparison.OrdinalIgnoreCase))
            return L("0x00000709 (Invalid Name / RPC) → Aktifkan RpcUseNamedPipeProtocol = 1 atau gunakan Local Port.",
                "0x00000709 (Invalid Name / RPC) → Enable RpcUseNamedPipeProtocol = 1 or use Local Port.");
        if (msg.Contains("0x00000bc4", StringComparison.OrdinalIgnoreCase))
            return L("0x00000bc4 (No Printers Found) → Aktifkan RPC Named Pipe, Discovery (FDResPub), & bersihkan cache CSR.",
                "0x00000bc4 (No Printers Found) → Enable RPC Named Pipe, Discovery (FDResPub) & clean CSR cache.");
        if (msg.Contains("0x00000005", StringComparison.OrdinalIgnoreCase))
            return L("0x00000005 (Access Denied) → Aktifkan AllowInsecureGuestAuth, PointAndPrint, & cek kredensial.",
                "0x00000005 (Access Denied) → Enable AllowInsecureGuestAuth, PointAndPrint & verify credentials.");
        if (msg.Contains("0x0000052e", StringComparison.OrdinalIgnoreCase) || msg.Contains("1326"))
            return L("0x0000052e (Logon Failure) → Username/password PC Host salah; hapus kredensial lama & login ulang.",
                "0x0000052e (Logon Failure) → Host username/password is wrong; clear old credentials & re-authenticate.");
        if (msg.Contains("0x000006ba", StringComparison.OrdinalIgnoreCase))
            return L("0x000006ba (RPC Unavailable) → Pastikan Spooler/RPCSS aktif & Port 135 terbuka di Firewall.",
                "0x000006ba (RPC Unavailable) → Ensure Spooler/RPCSS are running & Port 135 is open in Firewall.");
        if (msg.Contains("0x000006d9", StringComparison.OrdinalIgnoreCase))
            return L("0x000006d9 (No More Endpoints) → Nyalakan layanan Windows Defender Firewall (MpsSvc) & RpcEptMapper.",
                "0x000006d9 (No More Endpoints) → Start Windows Defender Firewall (MpsSvc) & RpcEptMapper services.");
        if (msg.Contains("0x00000040", StringComparison.OrdinalIgnoreCase) || msg.Contains("0x00000035", StringComparison.OrdinalIgnoreCase))
            return L("0x00000040 / 0x00000035 → Cek Ping, Port 445, profil Private, SMB Signing, & flush DNS.",
                "0x00000040 / 0x00000035 → Check Ping, Port 445, Private profile, SMB Signing & flush DNS.");
        if (msg.Contains("0x00000002", StringComparison.OrdinalIgnoreCase))
            return L("0x00000002 (File Not Found) → Bersihkan antrean spool & cache registry CSR.",
                "0x00000002 (File Not Found) → Clear spool queue & corrupt CSR registry cache.");
        if (msg.Contains("0x0000007e", StringComparison.OrdinalIgnoreCase) || msg.Contains("0x0000007c", StringComparison.OrdinalIgnoreCase))
            return L("0x0000007c / 0x0000007e → Salin mscms.dll ke spool\\drivers\\x64\\3\\ & perbaiki driver.",
                "0x0000007c / 0x0000007e → Restore mscms.dll to spool\\drivers\\x64\\3\\ & repair driver.");
        if (msg.Contains("0x000003e3", StringComparison.OrdinalIgnoreCase))
            return L("0x000003e3 (I/O Aborted) → Bersihkan antrean, matikan SNMP di port TCP/IP, & restart Spooler.",
                "0x000003e3 (I/O Aborted) → Clear queue, disable SNMP on TCP/IP ports & restart Spooler.");
        if (ev.EventId == 7031 || ev.EventId == 7034)
            return L("Print Spooler crash mendadak → Bersihkan file corrupt di spool\\PRINTERS & jalankan Fix Driver/CSR.",
                "Print Spooler crashed unexpectedly → Clear corrupt files in spool\\PRINTERS & run Driver/CSR Fix.");
        if (ev.EventId == 7036)
            return L("Print Spooler baru saja berubah status (Start/Stop). Gunakan Local Port atau Auto-Reconnect agar printer tidak hilang.",
                "Print Spooler service state changed (Start/Stop). Use Local Port or Auto-Reconnect so printers stay persistent.");
        if (ev.EventId == 372 || ev.EventId == 6161)
            return L("Dokumen gagal dicetak → Bersihkan antrean macet dan pastikan printer tidak Offline / WSD.",
                "Document failed to print → Clear stuck queue and verify printer is not Offline / WSD.");
        if (ev.EventId == 215 || ev.EventId == 600 || ev.EventId == 808)
            return L("Masalah driver printer → Jalankan Fix Driver/mscms.dll atau install driver sesuai arsitektur OS.",
                "Printer driver issue → Run Fix Driver/mscms.dll or install matching OS architecture driver.");

        return L("Periksa pesan log dan gunakan Tab 'Kamus 15 Error' atau Scan Mode Client/Server.",
            "Review log message and use '15 Error Guide' tab or run Client/Server diagnostics.");
    }
}
