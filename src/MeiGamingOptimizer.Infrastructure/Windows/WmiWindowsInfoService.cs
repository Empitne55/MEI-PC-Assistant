using System.Diagnostics;
using Microsoft.Win32;
using MeiGamingOptimizer.Core.Contracts;
using MeiGamingOptimizer.Core.Models;
using MeiGamingOptimizer.Infrastructure.Wmi;

namespace MeiGamingOptimizer.Infrastructure.Windows;

public sealed class WmiWindowsInfoService : IWindowsInfoService
{
    public Task<WindowsInfo> GetWindowsInfoAsync(CancellationToken ct = default)
    {
        return Task.Run(() =>
        {
            ct.ThrowIfCancellationRequested();
            var info = new WindowsInfo();

            foreach (var os in WmiHelper.Query(
                "SELECT Caption, Version, BuildNumber, OSArchitecture, InstallDate, TotalVisibleMemorySize FROM Win32_OperatingSystem"))
            {
                info.Caption = WmiHelper.Str(os, "Caption") ?? "";
                info.Version = WmiHelper.Str(os, "Version") ?? "";
                info.BuildNumber = WmiHelper.Str(os, "BuildNumber") ?? "";
                info.OsArchitecture = WmiHelper.Str(os, "OSArchitecture") ?? "";
                info.InstallDate = WmiHelper.Str(os, "InstallDate");
                info.TotalPhysicalMemoryBytes = (WmiHelper.U64(os, "TotalVisibleMemorySize") ?? 0) * 1024;
            }

            foreach (var cs in WmiHelper.Query("SELECT Manufacturer, Model, Name, UserName FROM Win32_ComputerSystem"))
            {
                info.SystemManufacturer = WmiHelper.Str(cs, "Manufacturer") ?? "";
                info.SystemModel = WmiHelper.Str(cs, "Model") ?? "";
                info.ComputerName = WmiHelper.Str(cs, "Name") ?? "";
                info.UserName = WmiHelper.Str(cs, "UserName") ?? "";
            }

            foreach (var u in WmiHelper.Query("SELECT HotFixID, Description, InstalledOn FROM Win32_QuickFixEngineering"))
            {
                info.RecentUpdates.Add(new UpdateInfo
                {
                    HotFixId = WmiHelper.Str(u, "HotFixID") ?? "",
                    Description = WmiHelper.Str(u, "Description") ?? "",
                    InstalledOn = WmiHelper.Str(u, "InstalledOn")
                });
            }

            var serviceNames = new[]
            {
                "wuauserv", "WinDefend", "mpssvc", "Dnscache", "Dhcp", "RpcSs", "PlugPlay",
                "SysMain", "WSearch", "NvContainerLocalSystem"
            };
            foreach (var s in WmiHelper.Query("SELECT Name, DisplayName, State, StartMode FROM Win32_Service"))
            {
                var name = (WmiHelper.Str(s, "Name") ?? "").Trim();
                if (serviceNames.Contains(name, StringComparer.OrdinalIgnoreCase))
                {
                    info.Services.Add(new ServiceInfo
                    {
                        Name = name,
                        DisplayName = WmiHelper.Str(s, "DisplayName") ?? "",
                        State = WmiHelper.Str(s, "State") ?? "",
                        StartMode = WmiHelper.Str(s, "StartMode") ?? ""
                    });
                }
            }

            try { info.ProcessCount = Process.GetProcesses().Length; } catch { }

            info.DefenderEnabled = ReadDefenderEnabled();
            info.VbsEnabled = ReadDword(@"HKEY_LOCAL_MACHINE\SYSTEM\CurrentControlSet\Control\DeviceGuard", "EnableVirtualizationBasedSecurity") is int vbs ? vbs != 0 : null;
            info.HvciEnabled = ReadDword(@"HKEY_LOCAL_MACHINE\SYSTEM\CurrentControlSet\Control\DeviceGuard\Scenarios\HypervisorEnforcedCodeIntegrity", "Enabled") is int hvci ? hvci != 0 : null;

            var gm = ReadDword(@"HKEY_CURRENT_USER\Software\Microsoft\GameBar", "AutoGameModeEnabled");
            info.GameModeEnabled = gm is int g ? g != 0 : null;

            var hags = ReadDword(@"HKEY_LOCAL_MACHINE\SYSTEM\CurrentControlSet\Control\GraphicsDrivers", "HwSchMode");
            info.HagsEnabled = hags is int h ? h == 2 : null;

            var trim = ReadDword(@"HKEY_LOCAL_MACHINE\SYSTEM\CurrentControlSet\Control\FileSystem", "DisableDeleteNotification");
            info.TrimEnabled = trim is int t ? t == 0 : null;

            ReadPowerPlan(info);

            return info;
        }, ct);
    }

    private static int? ReadDword(string keyPath, string valueName)
    {
        try
        {
            var v = Registry.GetValue(keyPath, valueName, null);
            if (v == null) return null;
            return Convert.ToInt32(v);
        }
        catch { return null; }
    }

    private static bool? ReadDefenderEnabled()
    {
        var d = ReadDword(@"HKEY_LOCAL_MACHINE\SOFTWARE\Microsoft\Windows Defender", "DisableAntiSpyware");
        if (d is int dv) return dv == 0;
        var rt = ReadDword(@"HKEY_LOCAL_MACHINE\SOFTWARE\Microsoft\Windows Defender\Real-Time Protection", "DisableRealtimeMonitoring");
        if (rt is int r) return r == 0;
        return null;
    }

    private static void ReadPowerPlan(WindowsInfo info)
    {
        try
        {
            var guid = Registry.GetValue(
                @"HKEY_LOCAL_MACHINE\SYSTEM\CurrentControlSet\Control\Power\User\PowerSchemes",
                "ActivePowerScheme", null)?.ToString();
            info.PowerPlanGuid = guid ?? "";
            info.PowerPlanName = guid switch
            {
                "381b4222-f694-41f0-9685-ff5bb260df2e" => "Сбалансированный",
                "8c5e7fda-e8bf-4a96-9a85-a6e23a8c635c" => "Высокая производительность",
                "a1841308-3541-4fab-bc81-f71556f20b4a" => "Экономия энергии",
                "ded574b5-45a0-4f42-8737-46345c09c238" => "Максимальная производительность",
                _ => guid ?? ""
            };
        }
        catch { }
    }
}
