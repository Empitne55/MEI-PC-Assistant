using System.Globalization;

namespace MeiPcAssistant.Core.Monitoring;

/// <summary>Internal hardware categories of the monitoring screen.</summary>
public enum SensorCategory
{
    Cpu,
    Gpu,
    Memory,
    Storage,
    Network,
    Other
}

/// <summary>
/// Pure classification and formatting rules used by the monitoring UI.
/// Missing values are never replaced with fabricated numbers: <see cref="FormatNumber"/>
/// returns <see cref="MissingValue"/> for a null reading.
/// </summary>
public static class MonitoringRules
{
    public const string MissingValue = "—";

    public static SensorCategory Classify(string? hardwareType)
    {
        var value = (hardwareType ?? string.Empty).Trim();
        if (value.Equals("Cpu", StringComparison.OrdinalIgnoreCase)) return SensorCategory.Cpu;
        if (value.StartsWith("Gpu", StringComparison.OrdinalIgnoreCase)) return SensorCategory.Gpu;
        if (value.Equals("Memory", StringComparison.OrdinalIgnoreCase)) return SensorCategory.Memory;
        if (value.Equals("Storage", StringComparison.OrdinalIgnoreCase)) return SensorCategory.Storage;
        if (value.Equals("Network", StringComparison.OrdinalIgnoreCase)) return SensorCategory.Network;
        return SensorCategory.Other;
    }

    public static bool IsNetworkNoise(string? hardwareName)
    {
        var name = hardwareName ?? string.Empty;
        return name.Contains("QoS", StringComparison.OrdinalIgnoreCase) ||
               name.Contains("WFP", StringComparison.OrdinalIgnoreCase) ||
               name.Contains("Native MAC", StringComparison.OrdinalIgnoreCase) ||
               name.Contains("LightWeight", StringComparison.OrdinalIgnoreCase) ||
               name.Contains("отладчик ядра", StringComparison.OrdinalIgnoreCase) ||
               name.Contains("Bluetooth", StringComparison.OrdinalIgnoreCase) ||
               name.Contains("Подключение по локальной сети*", StringComparison.OrdinalIgnoreCase);
    }

    public static string FormatNumber(double? value, string format, CultureInfo culture, string unit)
        => value.HasValue
            ? $"{value.Value.ToString(format, culture)} {unit}"
            : MissingValue;

    public static string FormatThroughput(double bytesPerSecond, CultureInfo culture, string kilobyteUnit, string megabyteUnit)
    {
        var value = Math.Max(0d, bytesPerSecond);
        return value >= 1024d * 1024d
            ? $"{(value / (1024d * 1024d)).ToString("0.00", culture)} {megabyteUnit}"
            : $"{(value / 1024d).ToString("0.0", culture)} {kilobyteUnit}";
    }
}
