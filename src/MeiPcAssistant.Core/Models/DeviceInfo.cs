namespace MeiPcAssistant.Core.Models;

/// <summary>Запись об одном PnP-устройстве, полученная из Windows (SetupAPI/Configuration Manager/реестр).</summary>
public sealed class DeviceInfo
{
    public string Name { get; init; } = "";
    public string DeviceClass { get; init; } = "";
    public MeiPcAssistant.Core.Enums.DeviceCategory Category { get; init; }
    public string Manufacturer { get; init; } = "";
    public string InstanceId { get; init; } = "";
    public IReadOnlyList<string> HardwareIds { get; init; } = Array.Empty<string>();
    public IReadOnlyList<string> CompatibleIds { get; init; } = Array.Empty<string>();
    public string Service { get; init; } = "";
    public string DriverVersion { get; init; } = "";
    public string DriverDate { get; init; } = "";
    public string DriverProvider { get; init; } = "";
    public string DriverInfPath { get; init; } = "";
    public string DriverInfSection { get; init; } = "";
    public string DriverKey { get; init; } = "";
    public uint StatusFlags { get; init; }
    public uint ProblemCode { get; init; }

    public bool IsProblem => ProblemCode != 0;
    public string HardwareId => HardwareIds.FirstOrDefault() ?? "";
}
