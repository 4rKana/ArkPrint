using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using ArkPrint.Models;
using ArkPrint.Services;

namespace ArkPrint;

public partial class MainWindow : Window
{
    private readonly PrinterDiagnosticsService _diagnostics = new();
    private readonly PrinterRepairService _repair = new();
    private List<KnownErrorSolution> _errorCatalog = new();
    private OsEnvironmentInfo _osInfo = new();
    private List<PrinterInfo> _cachedPrinters = new();
    private string _lastSpoolerState = "...";
    private int _lastStuckCount;
    private bool _isBusy;

    public MainWindow()
    {
        InitializeComponent();
        FitWindowToWorkArea();
        LocalizationService.LanguageChanged += OnLanguageChanged;
        Loaded += MainWindow_Loaded;
        Closed += (_, _) => LocalizationService.LanguageChanged -= OnLanguageChanged;
    }

    private static string L(string id, string en) => LocalizationService.Pick(id, en);

    private void FitWindowToWorkArea()
    {
        var wa = SystemParameters.WorkArea;
        double maxW = Math.Max(640, wa.Width - 32);
        double maxH = Math.Max(480, wa.Height - 32);

        if (Width > maxW) Width = maxW;
        if (Height > maxH) Height = maxH;
        if (MinWidth > maxW) MinWidth = maxW;
        if (MinHeight > maxH) MinHeight = maxH;

        Left = wa.Left + Math.Max(0, (wa.Width - Width) / 2);
        Top = wa.Top + Math.Max(0, (wa.Height - Height) / 2);
    }

    private void OnLanguageChanged()
    {
        if (!Dispatcher.CheckAccess())
        {
            Dispatcher.Invoke(OnLanguageChanged);
            return;
        }

        ApplyDynamicLanguageUpdates();
    }

    private void ApplyDynamicLanguageUpdates()
    {
        MenuLangId.IsChecked = !LocalizationService.IsEnglish;
        MenuLangEn.IsChecked = LocalizationService.IsEnglish;

        // Refresh DataGrid column headers (not in visual tree for DynamicResource)
        SetColHeader(ColClientCategory, "Str_ColCategory");
        SetColHeader(ColClientCheck, "Str_ColCheck");
        SetColHeader(ColClientStatus, "Str_ColStatus");
        SetColHeader(ColClientDetail, "Str_ColDetail");
        SetColHeader(ColClientAction, "Str_ColAction");

        SetColHeader(ColServerCategory, "Str_ColCategory");
        SetColHeader(ColServerCheck, "Str_ColCheck");
        SetColHeader(ColServerStatus, "Str_ColStatus");
        SetColHeader(ColServerDetail, "Str_ColDetail");
        SetColHeader(ColServerAction, "Str_ColAction");

        SetColHeader(ColLanCategory, "Str_ColCategory");
        SetColHeader(ColLanCheck, "Str_ColCheck");
        SetColHeader(ColLanStatus, "Str_ColStatus");
        SetColHeader(ColLanDetail, "Str_ColDetail");
        SetColHeader(ColLanAction, "Str_ColAction");

        SetColHeader(ColPrName, "Str_ColPrinterName");
        SetColHeader(ColPrDriver, "Str_ColDriver");
        SetColHeader(ColPrPort, "Str_ColPort");
        SetColHeader(ColPrShared, "Str_ColShared");
        SetColHeader(ColPrStatus, "Str_ColStatus");

        SetColHeader(ColErrCode, "Str_ColErrorCode");
        SetColHeader(ColErrCat, "Str_ColCategory");
        SetColHeader(ColErrTitle, "Str_ColIssue");
        SetColHeader(ColErrCause, "Str_ColRootCause");
        SetColHeader(ColErrFix, "Str_ColAutoFix");

        SetColHeader(ColEvTime, "Str_ColTime");
        SetColHeader(ColEvId, "Str_ColId");
        SetColHeader(ColEvLevel, "Str_ColLevel");
        SetColHeader(ColEvHint, "Str_ColAnalysis");
        SetColEvMsgHeader();

        // Reload localized 15-error catalog and reapply search filter
        _errorCatalog = PrinterDiagnosticsService.GetKnownErrorCatalog();
        FilterErrorCatalog();

        // Refresh dynamic summaries & badges
        if (!_isBusy)
            TxtStatusFooter.Text = L("Siap.", "Ready.");

        if (!string.IsNullOrEmpty(_osInfo.WindowsName))
            TxtAdminBadge.Text = _osInfo.IsAdministrator ? "Administrator" : L("Non-Admin", "Standard User");

        UpdateSpoolerSummaryText();
        GridPrinters.Items.Refresh();
        GridClientResults.Items.Refresh();
        GridServerResults.Items.Refresh();
        GridLanResults.Items.Refresh();
    }

    private void SetColEvMsgHeader() => SetColHeader(ColEvMsg, "Str_ColLogMessage");

    private static void SetColHeader(DataGridColumn col, string resKey)
    {
        if (Application.Current.TryFindResource(resKey) is string text)
            col.Header = text;
    }

    private void UpdateSpoolerSummaryText()
    {
        TxtSpoolerSummary.Text = L(
            $"Spooler: {_lastSpoolerState}  |  Antrean Macet: {(_lastStuckCount >= 0 ? _lastStuckCount : 0)}  |  Total Printer: {_cachedPrinters.Count}",
            $"Spooler: {_lastSpoolerState}  |  Stuck Jobs: {(_lastStuckCount >= 0 ? _lastStuckCount : 0)}  |  Total Printers: {_cachedPrinters.Count}");
    }

    private async void MainWindow_Loaded(object sender, RoutedEventArgs e)
    {
        FitWindowToWorkArea();
        ApplyDynamicLanguageUpdates();

        await RunBusyAsync(L("Mendeteksi sistem, printer, dan driver...", "Detecting system, printers, and drivers..."), async () =>
        {
            _osInfo = await Task.Run(SystemHelper.GetOsEnvironmentInfo);
            TxtOsInfo.Text = $"{_osInfo.WindowsName}  [{_osInfo.MachineName}]";
            TxtLocalIp.Text = $"IP: {_osInfo.PrimaryIp}";
            TxtAdminBadge.Text = _osInfo.IsAdministrator ? "Administrator" : L("Non-Admin", "Standard User");

            AppendLog(L(
                $"ArkPrint 2.0 siap. Sistem: {_osInfo.WindowsName} | IP Lokal: {_osInfo.PrimaryIp}",
                $"ArkPrint 2.0 ready. System: {_osInfo.WindowsName} | Local IP: {_osInfo.PrimaryIp}"));

            if (!_osInfo.IsAdministrator)
            {
                AppendLog(L(
                    "[PERINGATAN] Aplikasi tidak berjalan sebagai Administrator. Beberapa perbaikan mungkin gagal.",
                    "[WARNING] Application is not running as Administrator. Some repairs may fail."));
            }

            await RefreshPrintersInternalAsync();
            await RefreshDriversInternalAsync();
        });
    }

    private async Task RunBusyAsync(string statusText, Func<Task> work)
    {
        if (_isBusy) return;
        _isBusy = true;
        SetControlsEnabled(false);
        TxtStatusFooter.Text = statusText;
        ProgressBusy.Visibility = Visibility.Visible;

        try
        {
            await work();
        }
        catch (Exception ex)
        {
            AppendLog($"[ERROR] {ex.Message}");
            MessageBox.Show(L($"Terjadi kesalahan:\n{ex.Message}", $"An error occurred:\n{ex.Message}"),
                "ArkPrint 2.0", MessageBoxButton.OK, MessageBoxImage.Error);
        }
        finally
        {
            ProgressBusy.Visibility = Visibility.Collapsed;
            TxtStatusFooter.Text = L("Siap.", "Ready.");
            SetControlsEnabled(true);
            _isBusy = false;
        }
    }

    private void SetControlsEnabled(bool enabled)
    {
        TbScanClient.IsEnabled = enabled;
        TbFixClient.IsEnabled = enabled;
        TbHostMode.IsEnabled = enabled;
        TbLanMode.IsEnabled = enabled;
        TbCleanSpooler.IsEnabled = enabled;
        TbCatalog.IsEnabled = enabled;
        TbEvents.IsEnabled = enabled;

        BtnClientScan.IsEnabled = enabled;
        BtnClientFixAll.IsEnabled = enabled;
        BtnInstallAutoReconnect.IsEnabled = enabled;
        BtnRemoveAutoReconnect.IsEnabled = enabled;
        BtnInstallLocalPort.IsEnabled = enabled;
        BtnServerScan.IsEnabled = enabled;
        BtnServerFixAll.IsEnabled = enabled;
        BtnSharePrinter.IsEnabled = enabled;
        BtnLanScan.IsEnabled = enabled;
        BtnDisableSnmp.IsEnabled = enabled;
        BtnConvertWsd.IsEnabled = enabled;
        BtnInstallLan.IsEnabled = enabled;
        BtnFixDriverCsr.IsEnabled = enabled;
        BtnCleanSpooler.IsEnabled = enabled;
        BtnTestPage.IsEnabled = enabled;
        BtnRunQuickFix.IsEnabled = enabled;
        BtnLoadEvents.IsEnabled = enabled;
    }

    private void AppendLog(string message)
    {
        void Write()
        {
            TxtLog.AppendText($"[{DateTime.Now:HH:mm:ss}] {message}{Environment.NewLine}");
            TxtLog.ScrollToEnd();
        }

        if (Dispatcher.CheckAccess()) Write();
        else Dispatcher.Invoke(Write);
    }

    private async Task RefreshPrintersInternalAsync()
    {
        _lastSpoolerState = await SystemHelper.GetSpoolerServiceStateAsync();
        _lastStuckCount = SystemHelper.GetStuckSpoolFileCount();
        _cachedPrinters = await _diagnostics.GetPrintersAsync();

        GridPrinters.ItemsSource = _cachedPrinters;
        UpdateSpoolerSummaryText();

        var hostNames = _cachedPrinters
            .Where(p => !p.Name.StartsWith(@"\\", StringComparison.OrdinalIgnoreCase))
            .Select(p => p.Name)
            .ToList();
        CmbHostPrinters.ItemsSource = hostNames;
        if (hostNames.Count > 0 && CmbHostPrinters.SelectedIndex < 0)
            CmbHostPrinters.SelectedIndex = 0;

        var wsdOrdered = _cachedPrinters
            .OrderByDescending(p => p.IsWsdPort)
            .ThenBy(p => p.Name)
            .Select(p => p.Name)
            .ToList();
        CmbWsdPrinters.ItemsSource = wsdOrdered;
        if (wsdOrdered.Count > 0 && CmbWsdPrinters.SelectedIndex < 0)
            CmbWsdPrinters.SelectedIndex = 0;
    }

    private async Task RefreshDriversInternalAsync()
    {
        var drivers = await _diagnostics.GetInstalledDriversAsync();
        CmbDrivers.ItemsSource = drivers;
        CmbLanDrivers.ItemsSource = drivers;
        if (drivers.Count > 0)
        {
            if (CmbDrivers.SelectedIndex < 0) CmbDrivers.SelectedIndex = 0;
            if (CmbLanDrivers.SelectedIndex < 0) CmbLanDrivers.SelectedIndex = 0;
        }
    }

    // --- LANGUAGE SWITCHING ---

    private void MenuLangId_Click(object sender, RoutedEventArgs e)
    {
        LocalizationService.SetLanguage("ID");
        AppendLog("Bahasa diubah ke Bahasa Indonesia (ID).");
    }

    private void MenuLangEn_Click(object sender, RoutedEventArgs e)
    {
        LocalizationService.SetLanguage("EN");
        AppendLog("Language switched to English (EN).");
    }

    private void BtnToggleLang_Click(object sender, RoutedEventArgs e)
    {
        LocalizationService.ToggleLanguage();
        AppendLog(LocalizationService.IsEnglish
            ? "Language switched to English (EN)."
            : "Bahasa diubah ke Bahasa Indonesia (ID).");
    }

    // --- MENU BAR & WINRAR TOOLBAR SHORTCUTS ---

    private void MenuExit_Click(object sender, RoutedEventArgs e) => Close();

    private void MenuAbout_Click(object sender, RoutedEventArgs e)
    {
        MessageBox.Show(
            L(
                "ArkPrint v2.0 (Classic Edition)\n" +
                "Utilitas Diagnosis & Perbaikan Printer Jaringan Windows 10 / 11\n\n" +
                "Mendukung 15 kode error utama:\n" +
                "• Sharing & RPC: 0x0000011b, 0x00000709, 0x00000bc4, 0x00000005, 0x0000052e\n" +
                "• Jaringan & Service: 0x000006ba, 0x000006d9, 0x00000040, 0x00000035 (Error 53)\n" +
                "• Driver & Spooler: 0x00000002, 0x0000007c/7e, 0x000003e3\n" +
                "• LAN/Wi-Fi: WSD Offline, Timeout 9100/LPR 515, IPP/CUPS 401/403/404",
                "ArkPrint v2.0 (Classic Edition)\n" +
                "Windows 10 / 11 Network Printer Diagnostics & Repair Utility\n\n" +
                "Supports 15 common network printer errors:\n" +
                "• Sharing & RPC: 0x0000011b, 0x00000709, 0x00000bc4, 0x00000005, 0x0000052e\n" +
                "• Network & Services: 0x000006ba, 0x000006d9, 0x00000040, 0x00000035 (Error 53)\n" +
                "• Driver & Spooler: 0x00000002, 0x0000007c/7e, 0x000003e3\n" +
                "• LAN/Wi-Fi: WSD Offline, Timeout 9100/LPR 515, IPP/CUPS 401/403/404"),
            L("Tentang ArkPrint 2.0", "About ArkPrint 2.0"),
            MessageBoxButton.OK,
            MessageBoxImage.Information);
    }

    private void ToolbarScanClient_Click(object sender, RoutedEventArgs e)
    {
        MainTabs.SelectedIndex = 0;
        BtnClientScan_Click(sender, e);
    }

    private void ToolbarFixClient_Click(object sender, RoutedEventArgs e)
    {
        MainTabs.SelectedIndex = 0;
        BtnClientFixAll_Click(sender, e);
    }

    private void ToolbarScanServer_Click(object sender, RoutedEventArgs e)
    {
        MainTabs.SelectedIndex = 1;
        BtnServerScan_Click(sender, e);
    }

    private void ToolbarScanLan_Click(object sender, RoutedEventArgs e)
    {
        MainTabs.SelectedIndex = 2;
        BtnLanScan_Click(sender, e);
    }

    private void ToolbarCatalog_Click(object sender, RoutedEventArgs e) => MainTabs.SelectedIndex = 4;

    private void ToolbarEvents_Click(object sender, RoutedEventArgs e)
    {
        MainTabs.SelectedIndex = 5;
        BtnLoadEvents_Click(sender, e);
    }

    private bool TryCopyToClipboard(string text)
    {
        if (string.IsNullOrEmpty(text))
            return false;

        for (int attempt = 0; attempt < 5; attempt++)
        {
            try
            {
                Clipboard.SetDataObject(text, true);
                return true;
            }
            catch (ExternalException)
            {
                Thread.Sleep(50);
            }
            catch
            {
                break;
            }
        }

        try
        {
            using var proc = new Process();
            proc.StartInfo = new ProcessStartInfo
            {
                FileName = "clip.exe",
                RedirectStandardInput = true,
                UseShellExecute = false,
                CreateNoWindow = true
            };
            proc.Start();
            proc.StandardInput.Write(text);
            proc.StandardInput.Close();
            proc.WaitForExit(3000);
            return proc.ExitCode == 0;
        }
        catch
        {
            return false;
        }
    }

    // --- HEADER ---

    private void BtnCopyIp_Click(object sender, RoutedEventArgs e)
    {
        var ip = _osInfo.PrimaryIp;
        if (TryCopyToClipboard(ip))
        {
            AppendLog(L($"IP lokal disalin ke clipboard: {ip}", $"Local IP copied to clipboard: {ip}"));
            TxtStatusFooter.Text = L($"IP {ip} disalin ke clipboard.", $"IP {ip} copied to clipboard.");
        }
        else
        {
            AppendLog(L("[PERINGATAN] Gagal menyalin IP karena clipboard sedang dipakai aplikasi lain.",
                "[WARNING] Failed to copy IP because clipboard is locked by another app."));
        }
    }

    // --- TAB 1: MODE CLIENT ---

    private async void BtnClientScan_Click(object sender, RoutedEventArgs e)
    {
        var ip = TxtClientIp.Text.Trim();
        var share = TxtClientShare.Text.Trim();

        await RunBusyAsync(L("Menjalankan diagnosis Mode Client...", "Running Client Mode diagnostics..."), async () =>
        {
            var results = await _diagnostics.ScanClientAsync(ip, share, AppendLog);
            GridClientResults.ItemsSource = results;
        });
    }

    private async void BtnClientFixAll_Click(object sender, RoutedEventArgs e)
    {
        var ip = TxtClientIp.Text.Trim();
        var share = TxtClientShare.Text.Trim();
        var user = TxtClientUser.Text.Trim();
        var pass = TxtClientPass.Password;

        await RunBusyAsync(L("Menjalankan perbaikan otomatis Mode Client...", "Running Client Mode auto-repair..."), async () =>
        {
            var outcome = await _repair.FixClientAllAsync(ip, share, user, pass, AppendLog);
            var results = await _diagnostics.ScanClientAsync(ip, share, AppendLog);
            GridClientResults.ItemsSource = results;
            await RefreshPrintersInternalAsync();

            MessageBox.Show(outcome.Summary, L("Hasil Perbaikan Client", "Client Repair Result"),
                MessageBoxButton.OK, outcome.Success ? MessageBoxImage.Information : MessageBoxImage.Warning);
        });
    }

    private async void BtnInstallLocalPort_Click(object sender, RoutedEventArgs e)
    {
        var ip = TxtClientIp.Text.Trim();
        var share = TxtClientShare.Text.Trim();
        var localName = TxtLocalPrinterName.Text.Trim();
        var driver = CmbDrivers.SelectedItem?.ToString() ?? string.Empty;
        var user = TxtClientUser.Text.Trim();
        var pass = TxtClientPass.Password;

        await RunBusyAsync(L("Memasang printer via Local Port (Anti-Hilang)...", "Installing printer via Local Port..."), async () =>
        {
            var outcome = await _repair.InstallViaLocalPortAsync(ip, share, localName, driver, user, pass, AppendLog);
            await RefreshPrintersInternalAsync();
            var results = await _diagnostics.ScanClientAsync(ip, share, AppendLog);
            GridClientResults.ItemsSource = results;

            MessageBox.Show(outcome.Summary, "Local Port Printer",
                MessageBoxButton.OK, outcome.Success ? MessageBoxImage.Information : MessageBoxImage.Warning);
        });
    }

    private async void BtnInstallAutoReconnect_Click(object sender, RoutedEventArgs e)
    {
        var ip = TxtClientIp.Text.Trim();
        var share = TxtClientShare.Text.Trim();
        var user = TxtClientUser.Text.Trim();
        var pass = TxtClientPass.Password;

        await RunBusyAsync(L("Memasang Task Auto-Reconnect...", "Installing Auto-Reconnect task..."), async () =>
        {
            var outcome = await _repair.InstallAutoReconnectTaskAsync(ip, share, user, pass, AppendLog);
            MessageBox.Show(outcome.Summary, "Auto-Reconnect",
                MessageBoxButton.OK, outcome.Success ? MessageBoxImage.Information : MessageBoxImage.Warning);
        });
    }

    private async void BtnRemoveAutoReconnect_Click(object sender, RoutedEventArgs e)
    {
        await RunBusyAsync(L("Menghapus Task Auto-Reconnect...", "Removing Auto-Reconnect task..."), async () =>
        {
            var outcome = await _repair.RemoveAutoReconnectTaskAsync(AppendLog);
            MessageBox.Show(outcome.Summary, "Auto-Reconnect", MessageBoxButton.OK, MessageBoxImage.Information);
        });
    }

    private async void BtnRefreshDrivers_Click(object sender, RoutedEventArgs e)
    {
        await RunBusyAsync(L("Memuat ulang daftar driver...", "Reloading driver list..."), RefreshDriversInternalAsync);
    }

    // --- TAB 2: MODE SERVER / HOST ---

    private async void BtnServerScan_Click(object sender, RoutedEventArgs e)
    {
        await RunBusyAsync(L("Menjalankan diagnosis Mode Server / Host...", "Running Server / Host diagnostics..."), async () =>
        {
            var results = await _diagnostics.ScanServerAsync(AppendLog);
            GridServerResults.ItemsSource = results;
            await RefreshPrintersInternalAsync();
        });
    }

    private async void BtnServerFixAll_Click(object sender, RoutedEventArgs e)
    {
        await RunBusyAsync(L("Memperbaiki konfigurasi PC Host...", "Repairing Host PC configuration..."), async () =>
        {
            var outcome = await _repair.FixServerAllAsync(AppendLog);
            var results = await _diagnostics.ScanServerAsync(AppendLog);
            GridServerResults.ItemsSource = results;
            await RefreshPrintersInternalAsync();

            MessageBox.Show(outcome.Summary, L("Hasil Perbaikan Host", "Host Repair Result"),
                MessageBoxButton.OK, outcome.Success ? MessageBoxImage.Information : MessageBoxImage.Warning);
        });
    }

    private async void BtnSharePrinter_Click(object sender, RoutedEventArgs e)
    {
        var printerName = CmbHostPrinters.SelectedItem?.ToString() ?? string.Empty;
        var shareName = TxtHostShareName.Text.Trim();

        await RunBusyAsync(L($"Mengaktifkan Share untuk {printerName}...", $"Enabling share for {printerName}..."), async () =>
        {
            var outcome = await _repair.ShareLocalPrinterAsync(printerName, shareName, AppendLog);
            await RefreshPrintersInternalAsync();
            var results = await _diagnostics.ScanServerAsync(AppendLog);
            GridServerResults.ItemsSource = results;

            MessageBox.Show(outcome.Summary, L("Share Printer", "Printer Sharing"),
                MessageBoxButton.OK, outcome.Success ? MessageBoxImage.Information : MessageBoxImage.Warning);
        });
    }

    private void BtnCopyHostInfo_Click(object sender, RoutedEventArgs e)
    {
        var shared = _cachedPrinters.Where(p => p.Shared).Select(p => $@"\\{_osInfo.PrimaryIp}\{p.ShareName}").ToList();
        var info = shared.Count > 0
            ? L($"IP Host: {_osInfo.PrimaryIp}\r\nPrinter Share:\r\n", $"Host IP: {_osInfo.PrimaryIp}\r\nShared Printers:\r\n") + string.Join("\r\n", shared)
            : L($"IP Host: {_osInfo.PrimaryIp}\r\n(Belum ada printer yang di-share)", $"Host IP: {_osInfo.PrimaryIp}\r\n(No printers are currently shared)");

        if (TryCopyToClipboard(info))
        {
            AppendLog(L("Info Host disalin ke clipboard.", "Host info copied to clipboard."));
            MessageBox.Show(info, L("Info Host Disalin", "Host Info Copied"), MessageBoxButton.OK, MessageBoxImage.Information);
        }
        else
        {
            AppendLog(L("[PERINGATAN] Gagal menyalin Info Host ke clipboard.", "[WARNING] Failed to copy Host Info to clipboard."));
        }
    }

    // --- TAB 3: PRINTER LAN / WI-FI & IPP ---

    private async void BtnLanScan_Click(object sender, RoutedEventArgs e)
    {
        var ip = TxtLanIp.Text.Trim();
        var ippPath = TxtIppPath.Text.Trim();

        await RunBusyAsync(L("Memindai Printer LAN, WSD, Port 9100, LPR 515 & IPP 631...", "Scanning LAN printer, WSD, Port 9100, LPR 515 & IPP 631..."), async () =>
        {
            var results = await _diagnostics.ScanLanAndIppAsync(ip, ippPath, AppendLog);
            GridLanResults.ItemsSource = results;
            await RefreshPrintersInternalAsync();
        });
    }

    private async void BtnDisableSnmp_Click(object sender, RoutedEventArgs e)
    {
        await RunBusyAsync(L("Menonaktifkan SNMP Status di semua port TCP/IP...", "Disabling SNMP Status on all TCP/IP ports..."), async () =>
        {
            var outcome = await _repair.DisableSnmpOnAllTcpIpPortsAsync(AppendLog);
            var results = await _diagnostics.ScanLanAndIppAsync(TxtLanIp.Text.Trim(), TxtIppPath.Text.Trim(), AppendLog);
            GridLanResults.ItemsSource = results;

            MessageBox.Show(outcome.Summary, "SNMP TCP/IP",
                MessageBoxButton.OK, outcome.Success ? MessageBoxImage.Information : MessageBoxImage.Warning);
        });
    }

    private async void BtnConvertWsd_Click(object sender, RoutedEventArgs e)
    {
        var printerName = CmbWsdPrinters.SelectedItem?.ToString() ?? string.Empty;
        var ip = TxtLanIp.Text.Trim();

        await RunBusyAsync(L($"Mengonversi '{printerName}' dari WSD ke TCP/IP ({ip}:9100)...", $"Converting '{printerName}' from WSD to TCP/IP ({ip}:9100)..."), async () =>
        {
            var outcome = await _repair.ConvertWsdToTcpIpAsync(printerName, ip, AppendLog);
            await RefreshPrintersInternalAsync();
            var results = await _diagnostics.ScanLanAndIppAsync(ip, TxtIppPath.Text.Trim(), AppendLog);
            GridLanResults.ItemsSource = results;

            MessageBox.Show(outcome.Summary, L("Konversi WSD → TCP/IP", "WSD → TCP/IP Conversion"),
                MessageBoxButton.OK, outcome.Success ? MessageBoxImage.Information : MessageBoxImage.Warning);
        });
    }

    private async void BtnInstallLan_Click(object sender, RoutedEventArgs e)
    {
        var ip = TxtLanIp.Text.Trim();
        var protocol = (CmbLanProtocol.SelectedItem as ComboBoxItem)?.Content?.ToString() ?? "RAW";
        var lprQueue = TxtLprQueue.Text.Trim();
        var driver = CmbLanDrivers.SelectedItem?.ToString() ?? string.Empty;
        var printerName = TxtLanPrinterName.Text.Trim();

        await RunBusyAsync(L($"Memasang Printer LAN via {protocol}...", $"Installing LAN Printer via {protocol}..."), async () =>
        {
            var outcome = await _repair.InstallLanPrinterAsync(ip, protocol, lprQueue, printerName, driver, AppendLog);
            await RefreshPrintersInternalAsync();

            MessageBox.Show(outcome.Summary, L("Pasang Printer LAN", "Install LAN Printer"),
                MessageBoxButton.OK, outcome.Success ? MessageBoxImage.Information : MessageBoxImage.Warning);
        });
    }

    // --- TAB 4: SPOOLER & PRINTERS ---

    private async void BtnRefreshPrinters_Click(object sender, RoutedEventArgs e)
    {
        await RunBusyAsync(L("Memuat ulang daftar printer...", "Reloading printer list..."), RefreshPrintersInternalAsync);
    }

    private async void BtnFixDriverCsr_Click(object sender, RoutedEventArgs e)
    {
        await RunBusyAsync(L("Memperbaiki mscms.dll, izin spool, & cache CSR...", "Repairing mscms.dll, spool permissions & CSR cache..."), async () =>
        {
            var outcome = await _repair.FixDriverAndCsrCacheAsync(AppendLog);
            await RefreshPrintersInternalAsync();
            MessageBox.Show(outcome.Summary, L("Fix Driver & CSR", "Driver & CSR Fix"),
                MessageBoxButton.OK, outcome.Success ? MessageBoxImage.Information : MessageBoxImage.Warning);
        });
    }

    private async void BtnCleanSpooler_Click(object sender, RoutedEventArgs e)
    {
        await RunBusyAsync(L("Membersihkan antrean macet & merestart Print Spooler...", "Clearing stuck print queue & restarting Print Spooler..."), async () =>
        {
            await _repair.CleanSpoolerAndRestartAsync(AppendLog);
            await Task.Delay(1500);
            await RefreshPrintersInternalAsync();
            MessageBox.Show(
                L("Antrean Spooler telah dibersihkan dan layanan Print Spooler berhasil direstart.",
                  "Print queue has been cleared and the Print Spooler service was restarted."),
                "Print Spooler", MessageBoxButton.OK, MessageBoxImage.Information);
        });
    }

    private async void BtnTestPage_Click(object sender, RoutedEventArgs e)
    {
        if (GridPrinters.SelectedItem is not PrinterInfo selected)
        {
            MessageBox.Show(L("Pilih salah satu printer di tabel terlebih dahulu.", "Please select a printer from the table first."),
                "Test Page", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        await RunBusyAsync(L($"Mengirim Test Page ke {selected.Name}...", $"Sending Test Page to {selected.Name}..."), async () =>
        {
            var outcome = await _repair.SendTestPageAsync(selected.Name, AppendLog);
            MessageBox.Show(outcome.Summary, "Test Page",
                MessageBoxButton.OK, outcome.Success ? MessageBoxImage.Information : MessageBoxImage.Warning);
        });
    }

    // --- TAB 5: KAMUS & QUICK FIX 15 ERROR ---

    private void TxtErrorSearch_TextChanged(object sender, TextChangedEventArgs e) => FilterErrorCatalog();

    private void FilterErrorCatalog()
    {
        var q = TxtErrorSearch.Text.Trim();
        if (string.IsNullOrEmpty(q))
        {
            GridErrorCatalog.ItemsSource = _errorCatalog;
            return;
        }

        GridErrorCatalog.ItemsSource = _errorCatalog
            .Where(item =>
                item.Code.Contains(q, StringComparison.OrdinalIgnoreCase) ||
                item.Title.Contains(q, StringComparison.OrdinalIgnoreCase) ||
                item.Category.Contains(q, StringComparison.OrdinalIgnoreCase) ||
                item.RootCause.Contains(q, StringComparison.OrdinalIgnoreCase))
            .ToList();
    }

    private async void BtnRunQuickFix_Click(object sender, RoutedEventArgs e)
    {
        if (GridErrorCatalog.SelectedItem is not KnownErrorSolution selected)
        {
            MessageBox.Show(L("Pilih salah satu kode error dari tabel terlebih dahulu.", "Please select an error code from the table first."),
                "Quick Fix", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        if (selected.ActionKey == "INFO_OPEN_LAN_TAB")
        {
            MainTabs.SelectedIndex = 2;
            AppendLog(L("Dialihkan ke Tab 'Printer LAN / WSD / IPP' untuk menguji Port 631 (401/403/404).",
                "Switched to 'LAN / WSD / IPP' tab to probe Port 631 (401/403/404)."));
            return;
        }

        var ip = TxtClientIp.Text.Trim();
        await RunBusyAsync(L($"Menjalankan perbaikan khusus untuk {selected.Code}...", $"Running targeted fix for {selected.Code}..."), async () =>
        {
            var outcome = await _repair.ExecuteQuickFixByKeyAsync(selected.ActionKey, ip, AppendLog);
            await RefreshPrintersInternalAsync();
            MessageBox.Show(outcome.Summary, $"Quick Fix — {selected.Code}",
                MessageBoxButton.OK, outcome.Success ? MessageBoxImage.Information : MessageBoxImage.Warning);
        });
    }

    // --- TAB 6: EVENT LOGS ---

    private async void BtnLoadEvents_Click(object sender, RoutedEventArgs e)
    {
        await RunBusyAsync(L("Membaca Event Viewer Windows (PrintService & Spooler)...", "Reading Windows Event Viewer (PrintService & Spooler)..."), async () =>
        {
            var logs = await _diagnostics.GetPrinterEventLogsAsync(25);
            GridEvents.ItemsSource = logs;
            AppendLog(L($"Berhasil memuat {logs.Count} catatan log printer terbaru.", $"Loaded {logs.Count} recent printer event log entries."));
        });
    }

    // --- LOG PANEL ---

    private void BtnCopyLog_Click(object sender, RoutedEventArgs e)
    {
        if (!string.IsNullOrEmpty(TxtLog.Text) && TryCopyToClipboard(TxtLog.Text))
        {
            TxtStatusFooter.Text = L("Log aktivitas disalin ke clipboard.", "Activity log copied to clipboard.");
        }
    }

    private void BtnClearLog_Click(object sender, RoutedEventArgs e) => TxtLog.Clear();
}
