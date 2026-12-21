using MeiPcAssistant.Core.Contracts;
using MeiPcAssistant.Core.Enums;
using MeiPcAssistant.Core.Localization;
using MeiPcAssistant.Core.Models;

namespace MeiPcAssistant.Infrastructure.Recommendations;

/// <summary>Правила классификации проблем на основе РЕАЛЬНЫХ измерений (без выдумывания).</summary>
public sealed class RecommendationService : IRecommendationService
{
    private static LocalizationManager L => LocalizationManager.Instance;

    public List<Finding> Analyze(ScanResult result)
    {
        var findings = new List<Finding>();
        AnalyzeCpu(result, findings);
        AnalyzeMemory(result, findings);
        AnalyzeGpu(result, findings);
        AnalyzeDevices(result, findings);
        AnalyzeStorage(result, findings);
        AnalyzeWindows(result, findings);
        AnalyzeAutostart(result, findings);
        return findings;
    }

    private static void AnalyzeCpu(ScanResult r, List<Finding> f)
    {
        if (r.Hardware.Cpu == null)
            f.Add(new Finding
            {
                Title = L.Get("Rec_CpuMissing_Title"),
                Severity = Severity.NotSupported,
                Category = "CPU",
                Description = L.Get("Rec_CpuMissing_Desc"),
                Recommendation = L.Get("Rec_CpuMissing_Rec")
            });
    }

    private static void AnalyzeMemory(ScanResult r, List<Finding> f)
    {
        var mem = r.Hardware.Memory;
        if (mem == null || mem.TotalBytes == 0) return;
        var gb = mem.TotalBytes / 1073741824.0;
        if (gb < 8)
            f.Add(new Finding
            {
                Title = L.Get("Rec_RamLow_Title"),
                Severity = Severity.Important,
                Category = "RAM",
                Description = L.Format("Rec_RamLow_Desc", gb),
                Recommendation = L.Get("Rec_RamLow_Rec")
            });
        else if (gb < 16)
            f.Add(new Finding
            {
                Title = L.Get("Rec_RamBorder_Title"),
                Severity = Severity.Check,
                Category = "RAM",
                Description = L.Format("Rec_RamBorder_Desc", gb),
                Recommendation = L.Get("Rec_RamBorder_Rec")
            });
    }

    private static void AnalyzeGpu(ScanResult r, List<Finding> f)
    {
        var gpu = r.Hardware.PrimaryGpu;
        if (gpu == null)
        {
            f.Add(new Finding
            {
                Title = L.Get("Rec_GpuMissing_Title"),
                Severity = Severity.NotSupported,
                Category = "GPU",
                Description = L.Get("Rec_GpuMissing_Desc"),
                Recommendation = L.Get("Rec_GpuMissing_Rec")
            });
            return;
        }
        if (!gpu.IsDedicated)
            f.Add(new Finding
            {
                Title = L.Get("Rec_IntegratedGpu_Title"),
                Severity = Severity.Check,
                Category = "GPU",
                Description = L.Format("Rec_IntegratedGpu_Desc", gpu.Name),
                Recommendation = L.Get("Rec_IntegratedGpu_Rec")
            });
    }

    private static void AnalyzeStorage(ScanResult r, List<Finding> f)
    {
        if (r.Windows.TrimEnabled == false)
            f.Add(new Finding
            {
                Title = L.Get("Rec_TrimOff_Title"),
                Severity = Severity.Important,
                Category = "Storage",
                Description = L.Get("Rec_TrimOff_Desc"),
                Recommendation = L.Get("Rec_TrimOff_Rec")
            });
    }

    private static void AnalyzeDevices(ScanResult r, List<Finding> f)
    {
        foreach (var device in r.Hardware.Devices.Where(d => d.ProblemCode != 0))
        {
            f.Add(new Finding
            {
                Title = L.Format("Rec_DeviceProblem_Title", device.Name, device.ProblemCode),
                Severity = Severity.Important,
                Category = "Device",
                Description = L.Format(
                    "Rec_DeviceProblem_Desc", device.ProblemCode, device.Name, device.DeviceClass),
                Recommendation = L.Get("Rec_DeviceProblem_Rec")
            });
        }
    }

    private static void AnalyzeWindows(ScanResult r, List<Finding> f)
    {
        if (r.Windows.DefenderEnabled == false)
            f.Add(new Finding
            {
                Title = L.Get("Rec_DefenderOff_Title"),
                Severity = Severity.Critical,
                Category = "Security",
                Description = L.Get("Rec_DefenderOff_Desc"),
                Recommendation = L.Get("Rec_DefenderOff_Rec")
            });
        if (r.Windows.GameModeEnabled == false)
            f.Add(new Finding
            {
                Title = L.Get("Rec_GameModeOff_Title"),
                Severity = Severity.Check,
                Category = "Windows",
                Description = L.Get("Rec_GameModeOff_Desc"),
                Recommendation = L.Get("Rec_GameModeOff_Rec")
            });
        if (r.Windows.HagsEnabled == false)
            f.Add(new Finding
            {
                Title = L.Get("Rec_HagsOff_Title"),
                Severity = Severity.Check,
                Category = "Windows",
                Description = L.Get("Rec_HagsOff_Desc"),
                Recommendation = L.Get("Rec_HagsOff_Rec")
            });
    }

    private static void AnalyzeAutostart(ScanResult r, List<Finding> f)
    {
        if (r.Autostart.Count > 15)
            f.Add(new Finding
            {
                Title = L.Get("Rec_ManyAutostart_Title"),
                Severity = Severity.Check,
                Category = "Autostart",
                Description = L.Format("Rec_ManyAutostart_Desc", r.Autostart.Count),
                Recommendation = L.Get("Rec_ManyAutostart_Rec")
            });
    }
}
