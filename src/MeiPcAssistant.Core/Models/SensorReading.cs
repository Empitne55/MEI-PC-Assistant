namespace MeiPcAssistant.Core.Models;

public sealed class SensorReading
{
    public string HardwareType { get; init; } = "";
    public string HardwareName { get; init; } = "";
    public string SensorName { get; init; } = "";
    public string SensorType { get; init; } = "";
    public float? Value { get; init; }
    public float? Min { get; init; }
    public float? Max { get; init; }
    public string Identifier { get; init; } = "";
}
