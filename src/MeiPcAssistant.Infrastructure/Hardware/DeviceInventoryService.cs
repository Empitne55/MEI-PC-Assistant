using System.Runtime.InteropServices;
using System.Text;
using Microsoft.Win32;
using MeiPcAssistant.Core.Contracts;
using MeiPcAssistant.Core.Devices;
using MeiPcAssistant.Core.Models;
using Serilog;

namespace MeiPcAssistant.Infrastructure.Hardware;

/// <summary>
/// Инвентаризация присутствующих PnP-устройств через SetupAPI (SetupDi*),
/// Configuration Manager (CM_Get_DevNode_Status) и реестр драйверов Windows.
/// </summary>
public sealed class DeviceInventoryService : IDeviceInventoryService
{
    private readonly ILogger _logger;

    public DeviceInventoryService(ILogger logger)
    {
        _logger = logger;
    }

    public Task<IReadOnlyList<DeviceInfo>> GetDevicesAsync(CancellationToken ct = default)
        => Task.Run<IReadOnlyList<DeviceInfo>>(() => ReadDevices(ct), ct);

    private IReadOnlyList<DeviceInfo> ReadDevices(CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        var result = new List<DeviceInfo>();

        var set = NativeMethods.SetupDiGetClassDevs(
            IntPtr.Zero, IntPtr.Zero, IntPtr.Zero,
            NativeMethods.DIGCF_PRESENT | NativeMethods.DIGCF_ALLCLASSES);
        if (set == IntPtr.Zero || set == new IntPtr(-1))
        {
            _logger.Warning("Device inventory: SetupDiGetClassDevs failed (error {Error})", Marshal.GetLastWin32Error());
            return result;
        }

        try
        {
            uint index = 0;
            while (true)
            {
                ct.ThrowIfCancellationRequested();
                var data = new NativeMethods.SP_DEVINFO_DATA
                {
                    cbSize = (uint)Marshal.SizeOf<NativeMethods.SP_DEVINFO_DATA>()
                };
                if (!NativeMethods.SetupDiEnumDeviceInfo(set, index, ref data))
                    break;

                try
                {
                    result.Add(ReadDevice(set, ref data));
                }
                catch (Exception ex)
                {
                    _logger.Debug(ex, "Device inventory: skipped a device");
                }
                index++;
            }
        }
        finally
        {
            NativeMethods.SetupDiDestroyDeviceInfoList(set);
        }

        return result
            .OrderByDescending(d => d.ProblemCode != 0)
            .ThenBy(d => d.Category)
            .ThenBy(d => d.Name, StringComparer.InvariantCultureIgnoreCase)
            .ToList();
    }

    private DeviceInfo ReadDevice(IntPtr set, ref NativeMethods.SP_DEVINFO_DATA data)
    {
        var instanceId = GetInstanceId(set, ref data);
        var friendlyName = GetString(set, ref data, NativeMethods.SPDRP_FRIENDLYNAME);
        var deviceDesc = GetString(set, ref data, NativeMethods.SPDRP_DEVICEDESC);
        var name = DeviceClassifier.CleanDisplayName(
            string.IsNullOrWhiteSpace(friendlyName) ? deviceDesc : friendlyName);
        var deviceClass = GetString(set, ref data, NativeMethods.SPDRP_CLASS);
        var manufacturer = DeviceClassifier.CleanDisplayName(
            GetString(set, ref data, NativeMethods.SPDRP_MFG));
        var service = GetString(set, ref data, NativeMethods.SPDRP_SERVICE);
        var driverKey = GetString(set, ref data, NativeMethods.SPDRP_DRIVER);
        var hardwareIds = GetMultiString(set, ref data, NativeMethods.SPDRP_HARDWAREID);
        var compatibleIds = GetMultiString(set, ref data, NativeMethods.SPDRP_COMPATIBLEIDS);

        uint statusFlags = 0;
        uint problemCode = 0;
        var statusResult = NativeMethods.CM_Get_DevNode_Status(
            out statusFlags, out problemCode, data.DevInst, 0);
        if (statusResult != 0)
            problemCode = 0;

        var driver = ReadDriverKey(driverKey);
        return new DeviceInfo
        {
            Name = name,
            DeviceClass = deviceClass,
            Category = DeviceClassifier.Classify(deviceClass, name),
            Manufacturer = manufacturer,
            InstanceId = instanceId,
            HardwareIds = hardwareIds,
            CompatibleIds = compatibleIds,
            Service = service,
            DriverVersion = driver.Version,
            DriverDate = driver.Date,
            DriverProvider = driver.Provider,
            DriverInfPath = driver.InfPath,
            DriverInfSection = driver.InfSection,
            DriverKey = driverKey,
            StatusFlags = statusFlags,
            ProblemCode = problemCode
        };
    }

    private static string GetInstanceId(IntPtr set, ref NativeMethods.SP_DEVINFO_DATA data)
    {
        var buffer = new StringBuilder(512);
        if (NativeMethods.SetupDiGetDeviceInstanceId(
                set, ref data, buffer, buffer.Capacity, out var required))
            return buffer.ToString();
        if (required <= 0) return "";
        buffer = new StringBuilder((int)required);
        return NativeMethods.SetupDiGetDeviceInstanceId(
            set, ref data, buffer, buffer.Capacity, out _)
            ? buffer.ToString()
            : "";
    }

    private static string GetString(IntPtr set, ref NativeMethods.SP_DEVINFO_DATA data, uint property)
    {
        var bytes = GetPropertyBytes(set, ref data, property);
        return bytes is { Length: > 0 }
            ? Encoding.Unicode.GetString(bytes).TrimEnd('\0')
            : "";
    }

    private static IReadOnlyList<string> GetMultiString(
        IntPtr set, ref NativeMethods.SP_DEVINFO_DATA data, uint property)
    {
        var bytes = GetPropertyBytes(set, ref data, property);
        if (bytes is not { Length: > 0 }) return Array.Empty<string>();
        return Encoding.Unicode.GetString(bytes)
            .Split('\0', StringSplitOptions.RemoveEmptyEntries)
            .Select(s => s.Trim())
            .Where(s => s.Length > 0)
            .ToArray();
    }

    private static byte[]? GetPropertyBytes(
        IntPtr set, ref NativeMethods.SP_DEVINFO_DATA data, uint property)
    {
        NativeMethods.SetupDiGetDeviceRegistryProperty(
            set, ref data, property, out _, null, 0, out var required);
        if (required == 0) return null;

        var buffer = new byte[required];
        if (!NativeMethods.SetupDiGetDeviceRegistryProperty(
                set, ref data, property, out _, buffer, required, out required))
            return null;
        return buffer;
    }

    private static (string Version, string Date, string Provider, string InfPath, string InfSection)
        ReadDriverKey(string driverKey)
    {
        if (string.IsNullOrWhiteSpace(driverKey))
            return ("", "", "", "", "");

        try
        {
            using var key = Registry.LocalMachine.OpenSubKey(
                @"SYSTEM\CurrentControlSet\Control\Class\" + driverKey);
            if (key is null) return ("", "", "", "", "");

            var version = Convert.ToString(key.GetValue("DriverVersion")) ?? "";
            var date = DeviceClassifier.NormalizeDriverDate(Convert.ToString(key.GetValue("DriverDate")));
            var provider = DeviceClassifier.CleanDisplayName(Convert.ToString(key.GetValue("ProviderName")));
            var infPath = Convert.ToString(key.GetValue("InfPath")) ?? "";
            var infSection = Convert.ToString(key.GetValue("InfSection")) ?? "";
            return (version, date, provider, infPath, infSection);
        }
        catch
        {
            return ("", "", "", "", "");
        }
    }

    private static class NativeMethods
    {
        public const uint DIGCF_PRESENT = 0x00000002;
        public const uint DIGCF_ALLCLASSES = 0x00000004;

        public const uint SPDRP_DEVICEDESC = 0x00000000;
        public const uint SPDRP_HARDWAREID = 0x00000001;
        public const uint SPDRP_COMPATIBLEIDS = 0x00000002;
        public const uint SPDRP_SERVICE = 0x00000004;
        public const uint SPDRP_CLASS = 0x00000007;
        public const uint SPDRP_DRIVER = 0x00000009;
        public const uint SPDRP_MFG = 0x0000000B;
        public const uint SPDRP_FRIENDLYNAME = 0x0000000C;

        [StructLayout(LayoutKind.Sequential)]
        public struct SP_DEVINFO_DATA
        {
            public uint cbSize;
            public Guid ClassGuid;
            public uint DevInst;
            public IntPtr Reserved;
        }

        [DllImport("setupapi.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        public static extern IntPtr SetupDiGetClassDevs(
            IntPtr classGuid, IntPtr enumerator, IntPtr hwndParent, uint flags);

        [DllImport("setupapi.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        public static extern bool SetupDiEnumDeviceInfo(
            IntPtr deviceInfoSet, uint memberIndex, ref SP_DEVINFO_DATA deviceInfoData);

        [DllImport("setupapi.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        public static extern bool SetupDiGetDeviceInstanceId(
            IntPtr deviceInfoSet, ref SP_DEVINFO_DATA deviceInfoData,
            StringBuilder deviceInstanceId, int deviceInstanceIdSize, out int requiredSize);

        [DllImport("setupapi.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        public static extern bool SetupDiGetDeviceRegistryProperty(
            IntPtr deviceInfoSet, ref SP_DEVINFO_DATA deviceInfoData, uint property,
            out uint propertyRegDataType, byte[]? propertyBuffer, uint propertyBufferSize,
            out uint requiredSize);

        [DllImport("setupapi.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        public static extern bool SetupDiDestroyDeviceInfoList(IntPtr deviceInfoSet);

        [DllImport("cfgmgr32.dll")]
        public static extern uint CM_Get_DevNode_Status(
            out uint status, out uint problemNumber, uint devInst, uint flags);
    }
}
