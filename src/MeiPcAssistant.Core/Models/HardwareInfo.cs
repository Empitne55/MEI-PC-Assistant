namespace MeiPcAssistant.Core.Models;

public sealed class HardwareInfo
{
    public CpuInfo? Cpu { get; set; }
    public List<GpuInfo> Gpus { get; } = new();
    public MemoryInfo? Memory { get; set; }
    public MotherboardInfo? Motherboard { get; set; }
    public List<StorageDeviceInfo> Storage { get; } = new();
    public List<NetworkAdapterInfo> NetworkAdapters { get; } = new();
    public List<DisplayInfo> Displays { get; } = new();
    public List<DeviceInfo> Devices { get; } = new();

    /// <summary>Основной (дискретный, если есть) GPU.</summary>
    public GpuInfo? PrimaryGpu => Gpus.FirstOrDefault(g => g.IsDedicated) ?? Gpus.FirstOrDefault();
}

public sealed class CpuInfo
{
    public string Name { get; init; } = "";
    public string Manufacturer { get; init; } = "";
    public int Cores { get; init; }
    public int LogicalProcessors { get; init; }
    public uint MaxClockMhz { get; init; }
    public uint? CurrentClockMhz { get; init; }
}

public sealed class GpuInfo
{
    public string Name { get; init; } = "";
    public string Manufacturer { get; init; } = "";
    public string DriverVersion { get; init; } = "";
    public string? DriverDate { get; init; }
    public ulong AdapterRamBytes { get; init; }
    public bool IsDedicated { get; init; }
    public uint? CurrentHorizontal { get; init; }
    public uint? CurrentVertical { get; init; }
    public uint? CurrentRefresh { get; init; }
    public string PnpDeviceId { get; init; } = "";
}

public sealed class MemoryInfo
{
    public ulong TotalBytes { get; init; }
    public int ModuleCount { get; init; }
    public uint? SpeedMhz { get; init; }
    public string FormFactor { get; init; } = "";
    public string Type { get; init; } = "";
}

public sealed class MotherboardInfo
{
    public string Manufacturer { get; init; } = "";
    public string Product { get; init; } = "";
    public string Version { get; init; } = "";
    public string SerialNumber { get; init; } = "";
}

public sealed class StorageDeviceInfo
{
    public string Model { get; init; } = "";
    public string SerialNumber { get; init; } = "";
    public string InterfaceType { get; init; } = "";
    public string MediaType { get; init; } = "";
    public string FirmwareRevision { get; init; } = "";
    public ulong SizeBytes { get; init; }
}

public sealed class NetworkAdapterInfo
{
    public string Name { get; init; } = "";
    public string Manufacturer { get; init; } = "";
    public string MacAddress { get; init; } = "";
    public string AdapterType { get; init; } = "";
    public bool PhysicalAdapter { get; init; }
    public bool NetEnabled { get; init; }
    public ulong? SpeedBps { get; init; }
}

public sealed class DisplayInfo
{
    public string Name { get; init; } = "";
    public uint CurrentHorizontal { get; init; }
    public uint CurrentVertical { get; init; }
    public uint CurrentRefresh { get; init; }
}
