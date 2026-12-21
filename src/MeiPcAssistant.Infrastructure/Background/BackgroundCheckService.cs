using MeiPcAssistant.Core.Contracts;
using MeiPcAssistant.Core.Models;
using Serilog;

namespace MeiPcAssistant.Infrastructure.Background;

/// <summary>Один фоновый цикл проверки обновлений и управление состоянием уведомлений.</summary>
public sealed class BackgroundCheckService : IBackgroundCheckService
{
    private readonly ISettingsService _settings;
    private readonly IDriverUpdateService _updates;
    private readonly ILogger _logger;
    private readonly Func<DateTimeOffset> _now;

    public BackgroundCheckService(
        ISettingsService settings,
        IDriverUpdateService updates,
        ILogger logger)
        : this(settings, updates, logger, () => DateTimeOffset.Now)
    {
    }

    public BackgroundCheckService(
        ISettingsService settings,
        IDriverUpdateService updates,
        ILogger logger,
        Func<DateTimeOffset> now)
    {
        _settings = settings;
        _updates = updates;
        _logger = logger;
        _now = now;
    }

    public async Task<BackgroundCheckResult> RunAsync(CancellationToken ct = default)
    {
        var settings = _settings.Load();
        if (!settings.AutoMonitoringEnabled)
            return new BackgroundCheckResult { Executed = false, SkipReason = "disabled" };
        if (settings.PauseMonitoring)
            return new BackgroundCheckResult { Executed = false, SkipReason = "paused" };

        var now = _now();
        DriverUpdateScanResult scan;
        try
        {
            scan = await _updates.CheckWindowsUpdateAsync(ct).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            _logger.Warning(ex, "Background driver check failed");
            scan = new DriverUpdateScanResult
            {
                Succeeded = false,
                Error = ex.Message,
                CheckedAt = now.LocalDateTime
            };
        }

        settings.LastCheckUnix = now.ToUnixTimeSeconds();
        settings.LastCheckResult = scan.Succeeded ? "ok" : "failed";
        settings.LastCheckUpdateCount = scan.Updates.Count;
        settings.LastCheckError = scan.Succeeded ? "" : scan.Error;
        _settings.Save(settings);

        if (!scan.Succeeded)
            return new BackgroundCheckResult
            {
                Executed = true,
                Succeeded = false,
                CheckedAt = now,
                Error = scan.Error,
                UpdateCount = scan.Updates.Count
            };

        if (now.ToUnixTimeSeconds() < settings.SnoozeUntilUnix)
            return new BackgroundCheckResult
            {
                Executed = true,
                Succeeded = true,
                CheckedAt = now,
                UpdateCount = scan.Updates.Count
            };

        var ignored = new HashSet<string>(settings.IgnoredUpdateIds, StringComparer.OrdinalIgnoreCase);
        var notified = new HashSet<string>(settings.NotifiedUpdateIds, StringComparer.OrdinalIgnoreCase);
        var newUpdates = scan.Updates
            .Where(u => !ignored.Contains(KeyOf(u)) && !notified.Contains(KeyOf(u)))
            .ToList();

        return new BackgroundCheckResult
        {
            Executed = true,
            Succeeded = true,
            CheckedAt = now,
            UpdateCount = scan.Updates.Count,
            NewUpdates = newUpdates
        };
    }

    public void MarkNotified(IEnumerable<string> updateIds)
    {
        var settings = _settings.Load();
        foreach (var id in NormalizeIds(updateIds))
        {
            if (!settings.NotifiedUpdateIds.Contains(id, StringComparer.OrdinalIgnoreCase))
                settings.NotifiedUpdateIds.Add(id);
        }
        _settings.Save(settings);
    }

    public void Snooze(IEnumerable<string> updateIds, TimeSpan duration)
    {
        var settings = _settings.Load();
        var ids = new HashSet<string>(NormalizeIds(updateIds), StringComparer.OrdinalIgnoreCase);
        settings.NotifiedUpdateIds.RemoveAll(id => ids.Contains(id));
        settings.SnoozeUntilUnix = _now().Add(duration).ToUnixTimeSeconds();
        _settings.Save(settings);
    }

    public void Ignore(IEnumerable<string> updateIds)
    {
        var settings = _settings.Load();
        var ids = new HashSet<string>(NormalizeIds(updateIds), StringComparer.OrdinalIgnoreCase);
        foreach (var id in ids)
        {
            if (!settings.IgnoredUpdateIds.Contains(id, StringComparer.OrdinalIgnoreCase))
                settings.IgnoredUpdateIds.Add(id);
        }
        settings.NotifiedUpdateIds.RemoveAll(id => ids.Contains(id));
        _settings.Save(settings);
    }

    private static IEnumerable<string> NormalizeIds(IEnumerable<string> ids) =>
        ids.Where(id => !string.IsNullOrWhiteSpace(id))
            .Select(id => id.Trim())
            .Distinct(StringComparer.OrdinalIgnoreCase);

    private static string KeyOf(DriverUpdateInfo update) =>
        string.IsNullOrWhiteSpace(update.UpdateId) ? update.Title : update.UpdateId;
}
