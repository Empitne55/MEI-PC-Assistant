using System.Net;
using System.Text;
using MeiGamingOptimizer.Core;
using MeiGamingOptimizer.Core.Contracts;
using MeiGamingOptimizer.Core.Models;

namespace MeiGamingOptimizer.Infrastructure.Reports;

/// <summary>Формирование отчёта о состоянии ПК (Markdown / HTML).</summary>
public sealed class ReportService : IReportService
{
    public string BuildMarkdown(ScanResult result)
    {
        var sb = new StringBuilder();
        sb.AppendLine("# MEI Gaming Optimizer — отчёт о состоянии ПК");
        sb.AppendLine();
        sb.AppendLine($"> Сформировано: {result.ScannedAt:yyyy-MM-dd HH:mm:ss}");
        sb.AppendLine();
        sb.AppendLine("## Оборудование");
        sb.AppendLine($"- CPU: {result.Hardware.Cpu?.Name ?? "?"}");
        sb.AppendLine($"- GPU: {result.Hardware.PrimaryGpu?.Name ?? "?"} (драйвер {result.Hardware.PrimaryGpu?.DriverVersion ?? "?"})");
        sb.AppendLine($"- RAM: {FormatBytes(result.Hardware.Memory?.TotalBytes)}");
        sb.AppendLine($"- Материнская плата: {result.Hardware.Motherboard?.Manufacturer} {result.Hardware.Motherboard?.Product}");
        sb.AppendLine();
        sb.AppendLine("## Windows");
        sb.AppendLine($"- {result.Windows.Caption} {result.Windows.Version} (build {result.Windows.BuildNumber})");
        sb.AppendLine($"- Game Mode: {FormatBool(result.Windows.GameModeEnabled)}");
        sb.AppendLine($"- HAGS: {FormatBool(result.Windows.HagsEnabled)}");
        sb.AppendLine($"- Defender: {FormatBool(result.Windows.DefenderEnabled)}");
        sb.AppendLine($"- TRIM: {FormatBool(result.Windows.TrimEnabled)}");
        sb.AppendLine($"- Схема питания: {result.Windows.PowerPlanName}");
        sb.AppendLine();
        sb.AppendLine("## Найденные проблемы");
        if (result.Findings.Count == 0)
            sb.AppendLine("- Проблем не обнаружено.");
        foreach (var f in result.Findings)
            sb.AppendLine($"- [{f.Severity}] {f.Title}: {f.Description} Рекомендация: {f.Recommendation}");
        sb.AppendLine();
        sb.AppendLine("## Автозагрузка");
        if (result.Autostart.Count == 0)
            sb.AppendLine("- Пусто.");
        foreach (var a in result.Autostart)
            sb.AppendLine($"- {a.Name} — {a.Command}");
        return sb.ToString();
    }

    public string BuildHtml(ScanResult result)
    {
        var md = BuildMarkdown(result);
        var escaped = WebUtility.HtmlEncode(md);
        return "<!doctype html><html lang=\"ru\"><head><meta charset=\"utf-8\"><title>MEI отчёт</title>"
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

    private static string FormatBytes(ulong? b) => b is > 0 ? $"{b.Value / 1073741824.0:F1} GB" : "?";

    private static string FormatBool(bool? v) => v == null ? "не определено" : (v.Value ? "включено" : "выключено");
}
