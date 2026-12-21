using System.Net;
using System.Text;
using MeiPcAssistant.Core;
using MeiPcAssistant.Core.Contracts;
using MeiPcAssistant.Core.Localization;
using MeiPcAssistant.Core.Models;

namespace MeiPcAssistant.Infrastructure.Reports;

/// <summary>Формирование отчёта о состоянии ПК (Markdown / HTML).</summary>
public sealed class ReportService : IReportService
{
    private static LocalizationManager L => LocalizationManager.Instance;

    public string BuildMarkdown(ScanResult result)
    {
        var sb = new StringBuilder();
        sb.AppendLine("# " + L.Get("Report_Title"));
        sb.AppendLine();
        sb.AppendLine("> " + L.Format("Report_Generated", result.ScannedAt));
        sb.AppendLine();
        sb.AppendLine("## " + L.Get("Report_Section_Hardware"));
        sb.AppendLine("- " + L.Format("Report_Cpu", result.Hardware.Cpu?.Name ?? "?"));
        sb.AppendLine("- " + L.Format(
            "Report_Gpu", result.Hardware.PrimaryGpu?.Name ?? "?", result.Hardware.PrimaryGpu?.DriverVersion ?? "?"));
        sb.AppendLine("- " + L.Format("Report_Ram", FormatBytes(result.Hardware.Memory?.TotalBytes)));
        sb.AppendLine("- " + L.Format(
            "Report_Motherboard",
            $"{result.Hardware.Motherboard?.Manufacturer} {result.Hardware.Motherboard?.Product}".Trim()));
        sb.AppendLine();
        sb.AppendLine("## " + L.Get("Report_Section_Devices"));
        if (result.Hardware.Devices.Count == 0)
        {
            sb.AppendLine("- " + L.Get("Report_DevicesEmpty"));
        }
        else
        {
            foreach (var d in result.Hardware.Devices)
            {
                var driver = FormatDeviceDriver(d);
                var status = d.ProblemCode != 0
                    ? L.Format("Report_DeviceProblemFormat", d.ProblemCode)
                    : L.Get("Report_DeviceStatusOk");
                sb.AppendLine(L.Format(
                    "Report_DeviceFormat",
                    d.Name,
                    L.Get("DeviceCategory_" + d.Category),
                    string.IsNullOrWhiteSpace(d.Manufacturer) ? "—" : d.Manufacturer,
                    driver,
                    status,
                    string.IsNullOrWhiteSpace(d.HardwareId) ? "—" : d.HardwareId));
            }
        }
        sb.AppendLine();
        sb.AppendLine("## " + L.Get("Report_Section_Windows"));
        sb.AppendLine($"- {result.Windows.Caption} {result.Windows.Version} (build {result.Windows.BuildNumber})");
        sb.AppendLine("- " + L.Format("Report_GameMode", FormatBool(result.Windows.GameModeEnabled)));
        sb.AppendLine("- " + L.Format("Report_Hags", FormatBool(result.Windows.HagsEnabled)));
        sb.AppendLine("- " + L.Format("Report_Defender", FormatBool(result.Windows.DefenderEnabled)));
        sb.AppendLine("- " + L.Format("Report_Trim", FormatBool(result.Windows.TrimEnabled)));
        sb.AppendLine("- " + L.Format("Report_PowerPlan", result.Windows.PowerPlanName));
        sb.AppendLine();
        sb.AppendLine("## " + L.Get("Report_Section_Findings"));
        if (result.Findings.Count == 0)
            sb.AppendLine("- " + L.Get("Report_NoFindings"));
        foreach (var f in result.Findings)
        {
            var severity = L.Get("Severity_" + f.Severity);
            sb.AppendLine(L.Format("Report_FindingFormat", severity, f.Title, f.Description, f.Recommendation));
        }
        sb.AppendLine();
        sb.AppendLine("## " + L.Get("Report_Section_Autostart"));
        if (result.Autostart.Count == 0)
            sb.AppendLine("- " + L.Get("Report_AutostartEmpty"));
        foreach (var a in result.Autostart)
            sb.AppendLine($"- {a.Name} — {a.Command}");
        return sb.ToString();
    }

    public string BuildHtml(ScanResult result)
    {
        var md = BuildMarkdown(result);
        var escaped = WebUtility.HtmlEncode(md);
        var lang = L.CurrentLanguage;
        var title = WebUtility.HtmlEncode(L.Get("Report_HtmlTitle"));
        return $"<!doctype html><html lang=\"{lang}\"><head><meta charset=\"utf-8\"><title>{title}</title>"
             + "<style>body{background:#0b0b12;color:#e8e8f0;font-family:'Segoe UI',sans-serif;padding:24px;line-height:1.5}"
             + "pre{white-space:pre-wrap;font-family:Consolas,monospace}</style>"
             + $"</head><body><pre>{escaped}</pre></body></html>";
    }

    public async Task<string> SaveAsync(string content, string? fileName = null, CancellationToken ct = default)
    {
        var dir = AppPaths.ReportsDirectory;
        Directory.CreateDirectory(dir);
        var path = Path.Combine(dir, fileName ?? $"report-{DateTime.Now:yyyyMMdd-HHmmss}.md");
        await File.WriteAllTextAsync(path, content, ct).ConfigureAwait(false);
        return path;
    }

    private static string FormatBytes(ulong? b)
        => b is > 0 ? $"{b.Value / 1073741824.0:F1} {L.Get("Unit_GB")}" : "?";

    private static string FormatBool(bool? v) => v switch
    {
        null => L.Get("Report_Bool_Unknown"),
        true => L.Get("Report_Bool_Enabled"),
        false => L.Get("Report_Bool_Disabled")
    };

    private static string FormatDeviceDriver(DeviceInfo d)
    {
        var parts = new[] { d.DriverVersion, d.DriverDate, d.DriverProvider }
            .Where(s => !string.IsNullOrWhiteSpace(s))
            .ToArray();
        return parts.Length == 0
            ? L.Get("Report_DeviceDriverUnknown")
            : string.Join(", ", parts);
    }
}
