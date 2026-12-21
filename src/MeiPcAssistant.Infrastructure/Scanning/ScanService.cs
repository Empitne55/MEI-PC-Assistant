using Serilog;
using MeiPcAssistant.Core.Contracts;
using MeiPcAssistant.Core.Diagnostics;
using MeiPcAssistant.Core.Localization;
using MeiPcAssistant.Core.Models;

namespace MeiPcAssistant.Infrastructure.Scanning;

/// <summary>Оркестрация полного сканирования ПК.</summary>
public sealed class ScanService : IScanService
{
    private readonly IHardwareInfoService _hardware;
    private readonly IDeviceInventoryService _devices;
    private readonly IWindowsInfoService _windows;
    private readonly IAutostartService _autostart;
    private readonly ITweakService _tweaks;
    private readonly IRecommendationService _recommendations;
    private readonly ILogger _logger;

    public ScanService(
        IHardwareInfoService hardware,
        IDeviceInventoryService devices,
        IWindowsInfoService windows,
        IAutostartService autostart,
        ITweakService tweaks,
        IRecommendationService recommendations,
        ILogger logger)
    {
        _hardware = hardware;
        _devices = devices;
        _windows = windows;
        _autostart = autostart;
        _tweaks = tweaks;
        _recommendations = recommendations;
        _logger = logger;
    }

    public async Task<ScanResult> ScanAsync(IProgress<ScanProgress>? progress = null, CancellationToken ct = default)
    {
        _logger.Information("Scan started");
        var result = new ScanResult { ScannedAt = DateTime.Now };

        var L = LocalizationManager.Instance;
        progress?.Report(new ScanProgress(L.Get("Scan_Stage_Hardware"), 5));
        result.Hardware = await _hardware.GetHardwareInfoAsync(ct).ConfigureAwait(false);

        progress?.Report(new ScanProgress(L.Get("Scan_Stage_Devices"), 15));
        var devices = await _devices.GetDevicesAsync(ct).ConfigureAwait(false);
        result.Hardware.Devices.AddRange(devices);

        progress?.Report(new ScanProgress(L.Get("Scan_Stage_Windows"), 30));
        result.Windows = await _windows.GetWindowsInfoAsync(ct).ConfigureAwait(false);

        progress?.Report(new ScanProgress(L.Get("Scan_Stage_Autostart"), 55));
        result.Autostart.AddRange(await _autostart.GetAutostartEntriesAsync(ct).ConfigureAwait(false));

        progress?.Report(new ScanProgress(L.Get("Scan_Stage_Tweaks"), 75));
        result.TweakStates.AddRange(await _tweaks.GetStatesAsync(ct).ConfigureAwait(false));

        progress?.Report(new ScanProgress(L.Get("Scan_Stage_Recommendations"), 90));
        result.Findings.AddRange(_recommendations.Analyze(result));

        progress?.Report(new ScanProgress(L.Get("Scan_Stage_Done"), 100));
        _logger.Information("Scan finished: {Findings} findings", result.Findings.Count);
        return result;
    }
}
