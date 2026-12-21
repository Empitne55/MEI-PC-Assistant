using Serilog;
using MeiGamingOptimizer.Core.Contracts;
using MeiGamingOptimizer.Core.Diagnostics;
using MeiGamingOptimizer.Core.Models;

namespace MeiGamingOptimizer.Infrastructure.Scanning;

/// <summary>Оркестрация полного сканирования ПК.</summary>
public sealed class ScanService : IScanService
{
    private readonly IHardwareInfoService _hardware;
    private readonly IWindowsInfoService _windows;
    private readonly IAutostartService _autostart;
    private readonly ITweakService _tweaks;
    private readonly IRecommendationService _recommendations;
    private readonly ILogger _logger;

    public ScanService(
        IHardwareInfoService hardware,
        IWindowsInfoService windows,
        IAutostartService autostart,
        ITweakService tweaks,
        IRecommendationService recommendations,
        ILogger logger)
    {
        _hardware = hardware;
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

        progress?.Report(new ScanProgress("Сбор информации об оборудовании", 5));
        result.Hardware = await _hardware.GetHardwareInfoAsync(ct).ConfigureAwait(false);

        progress?.Report(new ScanProgress("Сбор информации о Windows", 30));
        result.Windows = await _windows.GetWindowsInfoAsync(ct).ConfigureAwait(false);

        progress?.Report(new ScanProgress("Анализ автозагрузки", 55));
        result.Autostart.AddRange(await _autostart.GetAutostartEntriesAsync(ct).ConfigureAwait(false));

        progress?.Report(new ScanProgress("Анализ системных настроек", 75));
        result.TweakStates.AddRange(await _tweaks.GetStatesAsync(ct).ConfigureAwait(false));

        progress?.Report(new ScanProgress("Формирование рекомендаций", 90));
        result.Findings.AddRange(_recommendations.Analyze(result));

        progress?.Report(new ScanProgress("Готово", 100));
        _logger.Information("Scan finished: {Findings} findings", result.Findings.Count);
        return result;
    }
}
