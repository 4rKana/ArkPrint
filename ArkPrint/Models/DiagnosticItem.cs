using ArkPrint.Services;

namespace ArkPrint.Models;

public enum DiagnosticStatus
{
    Ok,
    Warning,
    Error,
    Info
}

public class DiagnosticItem
{
    public string Category { get; set; } = string.Empty;
    public string CheckName { get; set; } = string.Empty;
    public DiagnosticStatus Status { get; set; } = DiagnosticStatus.Info;
    public string Detail { get; set; } = string.Empty;
    public string Recommendation { get; set; } = string.Empty;

    public string StatusLabel => Status switch
    {
        DiagnosticStatus.Ok => "OK",
        DiagnosticStatus.Warning => LocalizationService.Pick("PERINGATAN", "WARNING"),
        DiagnosticStatus.Error => "ERROR",
        _ => "INFO"
    };
}

public class PrinterInfo
{
    public string Name { get; set; } = string.Empty;
    public string DriverName { get; set; } = string.Empty;
    public string PortName { get; set; } = string.Empty;
    public bool Shared { get; set; }
    public string ShareName { get; set; } = string.Empty;
    public string Status { get; set; } = string.Empty;
    public bool IsWsdPort => PortName.StartsWith("WSD", StringComparison.OrdinalIgnoreCase);
    public string SharedDisplay => Shared
        ? LocalizationService.Pick($"Ya ({ShareName})", $"Yes ({ShareName})")
        : LocalizationService.Pick("Tidak", "No");
}

public class EventLogEntryInfo
{
    public string TimeCreated { get; set; } = string.Empty;
    public string Source { get; set; } = string.Empty;
    public int EventId { get; set; }
    public string Level { get; set; } = string.Empty;
    public string Message { get; set; } = string.Empty;
    public string FriendlyHint { get; set; } = string.Empty;
}

public class OsEnvironmentInfo
{
    public string WindowsName { get; set; } = "Windows";
    public int BuildNumber { get; set; }
    public bool IsWindows11 => BuildNumber >= 22000;
    public bool IsWindows11_24H2OrNewer => BuildNumber >= 26100;
    public bool IsAdministrator { get; set; }
    public string MachineName { get; set; } = Environment.MachineName;
    public List<string> LocalIpv4Addresses { get; set; } = new();
    public string PrimaryIp => LocalIpv4Addresses.FirstOrDefault() ?? "Tidak terdeteksi";
}

public class KnownErrorSolution
{
    public string Code { get; set; } = string.Empty;
    public string Category { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public string RootCause { get; set; } = string.Empty;
    public string AutomatedAction { get; set; } = string.Empty;
    public string ActionKey { get; set; } = string.Empty;
}
