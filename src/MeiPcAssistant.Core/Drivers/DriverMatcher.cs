using MeiPcAssistant.Core.Models;
using MeiPcAssistant.Core.Devices;
using MeiPcAssistant.Core.Enums;

namespace MeiPcAssistant.Core.Drivers;

/// <summary>
/// Сопоставляет отсутствующие драйверы устройств с обновлениями, найденными в Windows Update.
/// Точное совпадение HardwareID имеет приоритет; текстовое совпадение используется только как
/// осторожный fallback, когда Windows Update не вернул HardwareID для обновления.
/// </summary>
public static class DriverMatcher
{
    private static readonly HashSet<string> GenericTokens = new(StringComparer.OrdinalIgnoreCase)
    {
        "device", "devices", "driver", "drivers", "controller", "adapter", "family",
        "audio", "video", "network", "wireless", "bluetooth", "system", "windows",
        "microsoft", "generic", "update", "premium", "high", "definition", "composite",
        "pci", "express", "host", "root", "hub", "port", "class", "bus", "unknown",
        "vendor", "product", "integrated", "digital", "analog", "output", "input",
        "capture", "playback", "ethernet", "gigabit", "series"
    };

    public static bool IsMissingDriver(DeviceInfo device)
        => device.ProblemCode == 28
           || device.ProblemCode == 18
           || (device.ProblemCode != 0 && string.IsNullOrWhiteSpace(device.DriverVersion));

    public static DriverUpdateInfo? FindBestUpdate(
        DeviceInfo device,
        IEnumerable<DriverUpdateInfo>? updates)
    {
        if (updates is null) return null;

        var candidates = updates.Where(u => IsCompatibleUpdate(device, u)).ToList();
        if (candidates.Count == 0) return null;

        return candidates
            .OrderByDescending(u => HardwareMatchScore(device, u))
            .ThenByDescending(u => u.DriverDate ?? DateTime.MinValue)
            .First();
    }

    public static bool IsCompatibleUpdate(DeviceInfo device, DriverUpdateInfo update)
    {
        if (update.HardwareIds.Count > 0 && HardwareMatchScore(device, update) > 0)
            return true;

        // Если WUA не сообщил HardwareID, допускаем совпадение по категории и вендору
        // (например, Realtek Audio + обновление Realtek MEDIA). Пользователь всё равно
        // подтверждает установку и видит название обновления.
        if (update.HardwareIds.Count > 0) return false;
        if (string.IsNullOrWhiteSpace(update.Title)) return false;

        var updateCategory = DeviceClassifier.Classify(update.DriverClass, update.Model);
        if (updateCategory != DeviceCategory.Other && updateCategory != device.Category)
            return false;

        var updateText = $"{update.Title} {update.Manufacturer} {update.Model}";
        return VendorTokens(device).Any(token =>
            updateText.Contains(token, StringComparison.OrdinalIgnoreCase));
    }

    private static int HardwareMatchScore(DeviceInfo device, DriverUpdateInfo update)
    {
        if (update.HardwareIds.Count == 0) return 0;
        var deviceIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var id in device.HardwareIds)
            if (!string.IsNullOrWhiteSpace(id)) deviceIds.Add(id.Trim());
        foreach (var id in device.CompatibleIds)
            if (!string.IsNullOrWhiteSpace(id)) deviceIds.Add(id.Trim());

        return update.HardwareIds.Any(id => deviceIds.Contains(id.Trim())) ? 2 : 0;
    }

    private static IEnumerable<string> VendorTokens(DeviceInfo device)
    {
        static IEnumerable<string> SplitTokens(string text) => text
            .Split(new[] { ' ', '(', ')', ',', '.', ';', '-', '_', '/', '\\', '+', '&' },
                StringSplitOptions.RemoveEmptyEntries)
            .Select(t => t.Trim())
            .Where(t => t.Length >= 4 && !GenericTokens.Contains(t))
            .Distinct(StringComparer.OrdinalIgnoreCase);

        var manufacturerTokens = SplitTokens(device.Manufacturer).ToList();
        return manufacturerTokens.Count > 0
            ? manufacturerTokens
            : SplitTokens(device.Name);
    }
}
