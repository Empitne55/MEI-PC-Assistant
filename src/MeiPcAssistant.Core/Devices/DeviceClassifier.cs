using System.Globalization;
using MeiPcAssistant.Core.Enums;

namespace MeiPcAssistant.Core.Devices;

/// <summary>Чистые правила классификации устройств и нормализации данных драйвера.</summary>
public static class DeviceClassifier
{
    public static DeviceCategory Classify(string? deviceClass, string? name)
    {
        var cls = (deviceClass ?? "").Trim();
        var n = name ?? "";

        if (EqualsClass(cls, "Processor")) return DeviceCategory.Processor;
        if (EqualsClass(cls, "Display")) return DeviceCategory.Graphics;
        if (EqualsClass(cls, "Monitor")) return DeviceCategory.Monitor;
        if (EqualsClass(cls, "Net"))
        {
            if (ContainsAny(n, "Wi-Fi", "WiFi", "Wireless", "WLAN", "802.11"))
                return DeviceCategory.Wifi;
            if (ContainsAny(n, "Bluetooth"))
                return DeviceCategory.Bluetooth;
            return DeviceCategory.Ethernet;
        }
        if (EqualsClass(cls, "Bluetooth")) return DeviceCategory.Bluetooth;
        if (EqualsAnyClass(cls, "MEDIA", "AudioEndpoint", "AudioProcessingObject"))
            return DeviceCategory.Audio;
        if (EqualsAnyClass(cls, "USB", "USBDevice")) return DeviceCategory.Usb;
        if (EqualsAnyClass(cls, "HIDClass", "Keyboard", "Mouse", "PointingDevice"))
            return DeviceCategory.Input;
        if (EqualsAnyClass(cls, "Printer", "PrintQueue")) return DeviceCategory.Printer;
        if (EqualsAnyClass(cls, "SCSIAdapter", "DiskDrive", "HDC", "Volume", "VolumeSnapshot"))
            return DeviceCategory.Storage;
        if (EqualsAnyClass(cls, "System", "Computer", "Firmware")) return DeviceCategory.Chipset;
        return DeviceCategory.Other;
    }

    /// <summary>
    /// Убирает служебную INF-обёртку вида "@oem17.inf,%key%;NVIDIA GeForce RTX 4060"
    /// и возвращает только читаемое имя.
    /// </summary>
    public static string CleanDisplayName(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw)) return "";
        var value = raw.Trim();
        if (value.StartsWith('@'))
        {
            var separator = value.LastIndexOf(';');
            if (separator >= 0 && separator < value.Length - 1)
                value = value[(separator + 1)..].Trim();
        }
        return value;
    }

    /// <summary>Приводит дату драйвера из реестра (11-28-2026, 28.11.2026) к ISO-виду.</summary>
    public static string NormalizeDriverDate(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw)) return "";
        var value = raw.Trim();
        var formats = new[]
        {
            "M-d-yyyy", "MM-dd-yyyy", "d.M.yyyy", "dd.MM.yyyy",
            "yyyy-MM-dd", "M/d/yyyy", "dd/MM/yyyy"
        };
        if (DateTime.TryParseExact(value, formats, CultureInfo.InvariantCulture,
                DateTimeStyles.None, out var parsed) ||
            DateTime.TryParse(value, CultureInfo.InvariantCulture, DateTimeStyles.None, out parsed))
            return parsed.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        return value;
    }

    private static bool EqualsClass(string cls, string expected) =>
        string.Equals(cls, expected, StringComparison.OrdinalIgnoreCase);

    private static bool EqualsAnyClass(string cls, params string[] expected) =>
        expected.Any(e => EqualsClass(cls, e));

    private static bool ContainsAny(string value, params string[] parts) =>
        parts.Any(p => value.Contains(p, StringComparison.OrdinalIgnoreCase));
}
