using System.Globalization;
using MeiPcAssistant.Core.Localization;
using MeiPcAssistant.Core.Models;
using MeiPcAssistant.Core.Monitoring;

namespace MeiPcAssistant.App.ViewModels.Monitoring;

public sealed record MonitorMetric(string Label, string Value);

/// <summary>Строка таблицы датчиков; пересоздаётся при обновлении и смене языка.</summary>
public sealed class SensorRow
{
    public SensorRow(SensorReading reading)
    {
        Hardware = reading.HardwareName;
        Sensor = reading.SensorName;
        Type = LocalizationManager.Instance.TryGet("SensorType_" + reading.SensorType, out var localized)
            ? localized
            : reading.SensorType;
        Value = FormatReading(reading);
    }

    public string Hardware { get; }
    public string Sensor { get; }
    public string Type { get; }
    public string Value { get; }

    public static string FormatReading(SensorReading reading)
    {
        if (!reading.Value.HasValue) return MonitoringRules.MissingValue;
        var value = reading.Value.Value;
        var l = LocalizationManager.Instance;
        var culture = CultureInfo.CurrentCulture;
        return reading.SensorType switch
        {
            "Temperature" => MonitoringRules.FormatNumber(value, "0.0", culture, l.Get("Unit_C")),
            "Load" or "Control" or "Level" => MonitoringRules.FormatNumber(value, "0.0", culture, l.Get("Unit_Percent")),
            "Clock" or "Frequency" => MonitoringRules.FormatNumber(value, "0", culture, l.Get("Unit_MHz")),
            "Fan" => MonitoringRules.FormatNumber(value, "0", culture, l.Get("Unit_Rpm")),
            "Power" or "Energy" => MonitoringRules.FormatNumber(value, "0.0", culture, l.Get("Unit_W")),
            "Voltage" => MonitoringRules.FormatNumber(value, "0.00", culture, l.Get("Unit_V")),
            "Data" => MonitoringRules.FormatNumber(value, "0.00", culture, l.Get("Unit_GB")),
            "SmallData" => MonitoringRules.FormatNumber(value, "0", culture, l.Get("Unit_MB")),
            "Throughput" => FormatSpeed(value),
            _ => value.ToString("0.##", culture)
        };
    }

    public static string FormatSpeed(double bytesPerSecond)
    {
        var l = LocalizationManager.Instance;
        return MonitoringRules.FormatThroughput(
            bytesPerSecond,
            CultureInfo.CurrentCulture,
            l.Get("Unit_KBps"),
            l.Get("Unit_MBps"));
    }
}
