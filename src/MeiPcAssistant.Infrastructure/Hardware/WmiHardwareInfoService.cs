using MeiPcAssistant.Core.Contracts;
using MeiPcAssistant.Core.Models;
using MeiPcAssistant.Infrastructure.Wmi;

namespace MeiPcAssistant.Infrastructure.Hardware;

public sealed class WmiHardwareInfoService : IHardwareInfoService
{
    public Task<HardwareInfo> GetHardwareInfoAsync(CancellationToken ct = default)
    {
        return Task.Run(() =>
        {
            ct.ThrowIfCancellationRequested();
            var info = new HardwareInfo();

            foreach (var cpu in WmiHelper.Query(
                "SELECT Name, Manufacturer, NumberOfCores, NumberOfLogicalProcessors, MaxClockSpeed, CurrentClockSpeed FROM Win32_Processor"))
            {
                info.Cpu = new CpuInfo
                {
                    Name = (WmiHelper.Str(cpu, "Name") ?? "").Trim(),
                    Manufacturer = WmiHelper.Str(cpu, "Manufacturer") ?? "",
                    Cores = (int)(WmiHelper.U32(cpu, "NumberOfCores") ?? 0),
                    LogicalProcessors = (int)(WmiHelper.U32(cpu, "NumberOfLogicalProcessors") ?? 0),
                    MaxClockMhz = WmiHelper.U32(cpu, "MaxClockSpeed") ?? 0,
                    CurrentClockMhz = WmiHelper.U32(cpu, "CurrentClockSpeed")
                };
            }

            foreach (var gpu in WmiHelper.Query(
                "SELECT Name, AdapterCompatibility, DriverVersion, DriverDate, AdapterRAM, PNPDeviceID, CurrentHorizontalResolution, CurrentVerticalResolution, CurrentRefreshRate FROM Win32_VideoController"))
            {
                var name = (WmiHelper.Str(gpu, "Name") ?? "").Trim();
                info.Gpus.Add(new GpuInfo
                {
                    Name = name,
                    Manufacturer = WmiHelper.Str(gpu, "AdapterCompatibility") ?? "",
                    DriverVersion = WmiHelper.Str(gpu, "DriverVersion") ?? "",
                    DriverDate = WmiHelper.Str(gpu, "DriverDate"),
                    AdapterRamBytes = WmiHelper.U64(gpu, "AdapterRAM") ?? 0,
                    IsDedicated = IsDedicated(name),
                    CurrentHorizontal = WmiHelper.U32(gpu, "CurrentHorizontalResolution"),
                    CurrentVertical = WmiHelper.U32(gpu, "CurrentVerticalResolution"),
                    CurrentRefresh = WmiHelper.U32(gpu, "CurrentRefreshRate"),
                    PnpDeviceId = WmiHelper.Str(gpu, "PNPDeviceID") ?? ""
                });
            }

            ulong totalMem = 0;
            uint? speed = null;
            string formFactor = "";
            string type = "";
            int moduleCount = 0;
            foreach (var mem in WmiHelper.Query(
                "SELECT Capacity, Speed, ConfiguredClockSpeed, SMBIOSMemoryType, FormFactor FROM Win32_PhysicalMemory"))
            {
                totalMem += WmiHelper.U64(mem, "Capacity") ?? 0;
                speed ??= WmiHelper.U32(mem, "ConfiguredClockSpeed") ?? WmiHelper.U32(mem, "Speed");
                formFactor = WmiHelper.Str(mem, "FormFactor") ?? "";
                type = WmiHelper.Str(mem, "SMBIOSMemoryType") ?? "";
                moduleCount++;
            }
            info.Memory = new MemoryInfo
            {
                TotalBytes = totalMem,
                ModuleCount = moduleCount,
                SpeedMhz = speed,
                FormFactor = formFactor,
                Type = type
            };

            foreach (var mb in WmiHelper.Query("SELECT Manufacturer, Product, Version, SerialNumber FROM Win32_BaseBoard"))
            {
                info.Motherboard = new MotherboardInfo
                {
                    Manufacturer = WmiHelper.Str(mb, "Manufacturer") ?? "",
                    Product = WmiHelper.Str(mb, "Product") ?? "",
                    Version = WmiHelper.Str(mb, "Version") ?? "",
                    SerialNumber = WmiHelper.Str(mb, "SerialNumber") ?? ""
                };
            }

            foreach (var d in WmiHelper.Query("SELECT Model, SerialNumber, InterfaceType, MediaType, FirmwareRevision, Size FROM Win32_DiskDrive"))
            {
                info.Storage.Add(new StorageDeviceInfo
                {
                    Model = WmiHelper.Str(d, "Model") ?? "",
                    SerialNumber = WmiHelper.Str(d, "SerialNumber") ?? "",
                    InterfaceType = WmiHelper.Str(d, "InterfaceType") ?? "",
                    MediaType = WmiHelper.Str(d, "MediaType") ?? "",
                    FirmwareRevision = WmiHelper.Str(d, "FirmwareRevision") ?? "",
                    SizeBytes = WmiHelper.U64(d, "Size") ?? 0
                });
            }

            foreach (var a in WmiHelper.Query(
                "SELECT Name, Manufacturer, MACAddress, AdapterType, PhysicalAdapter, NetEnabled, Speed FROM Win32_NetworkAdapter"))
            {
                info.NetworkAdapters.Add(new NetworkAdapterInfo
                {
                    Name = WmiHelper.Str(a, "Name") ?? "",
                    Manufacturer = WmiHelper.Str(a, "Manufacturer") ?? "",
                    MacAddress = WmiHelper.Str(a, "MACAddress") ?? "",
                    AdapterType = WmiHelper.Str(a, "AdapterType") ?? "",
                    PhysicalAdapter = WmiHelper.Bool(a, "PhysicalAdapter") ?? false,
                    NetEnabled = WmiHelper.Bool(a, "NetEnabled") ?? false,
                    SpeedBps = WmiHelper.U64(a, "Speed")
                });
            }

            var seen = new HashSet<string>();
            foreach (var gpu in info.Gpus)
            {
                if (gpu.CurrentHorizontal.HasValue && gpu.CurrentVertical.HasValue)
                {
                    var key = $"{gpu.CurrentHorizontal}x{gpu.CurrentVertical}@{gpu.CurrentRefresh}";
                    if (seen.Add(key))
                    {
                        info.Displays.Add(new DisplayInfo
                        {
                            Name = gpu.Name,
                            CurrentHorizontal = gpu.CurrentHorizontal.Value,
                            CurrentVertical = gpu.CurrentVertical.Value,
                            CurrentRefresh = gpu.CurrentRefresh ?? 0
                        });
                    }
                }
            }

            return info;
        }, ct);
    }

    private static bool IsDedicated(string name) =>
        name.Contains("NVIDIA", StringComparison.OrdinalIgnoreCase) ||
        name.Contains("GeForce", StringComparison.OrdinalIgnoreCase) ||
        name.Contains("RTX", StringComparison.OrdinalIgnoreCase) ||
        name.Contains("GTX", StringComparison.OrdinalIgnoreCase) ||
        name.Contains("Radeon", StringComparison.OrdinalIgnoreCase) ||
        name.Contains("RX ", StringComparison.OrdinalIgnoreCase) ||
        name.Contains("Arc", StringComparison.OrdinalIgnoreCase);
}
