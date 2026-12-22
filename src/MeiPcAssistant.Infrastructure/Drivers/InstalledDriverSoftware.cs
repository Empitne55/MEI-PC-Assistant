using System.Security;
using Microsoft.Win32;

namespace MeiPcAssistant.Infrastructure.Drivers;

/// <summary>
/// Определяет версию установленного пакета драйверов по данным «Установка и удаление программ».
/// Нужен для пакетов, которые устанавливаются EXE-установщиком и не представлены одним INF.
/// </summary>
internal static class InstalledDriverSoftware
{
    private static readonly string[] AmdChipsetNames =
    {
        "AMD Chipset Software",
        "AMD_Chipset_Drivers",
        "AMD Chipset Drivers"
    };

    public static string? GetAmdChipsetVersion()
        => SelectHighestVersion(ReadUninstallEntries(), AmdChipsetNames);

    internal static string? SelectHighestVersion(
        IEnumerable<(string Name, string Version)> entries,
        IEnumerable<string> displayNameFragments)
    {
        var fragments = displayNameFragments
            .Where(f => !string.IsNullOrWhiteSpace(f))
            .ToList();
        Version? best = null;
        string? bestText = null;

        foreach (var (name, version) in entries)
        {
            if (string.IsNullOrWhiteSpace(name) || string.IsNullOrWhiteSpace(version)) continue;
            if (!fragments.Any(f => name.Contains(f, StringComparison.OrdinalIgnoreCase))) continue;
            if (!Version.TryParse(version.Trim(), out var parsed)) continue;
            if (best is not null && parsed <= best) continue;
            best = parsed;
            bestText = version.Trim();
        }

        return bestText;
    }

    private static List<(string Name, string Version)> ReadUninstallEntries()
    {
        var result = new List<(string, string)>();
        foreach (var hive in new[] { RegistryHive.LocalMachine, RegistryHive.CurrentUser })
        {
            foreach (var view in new[] { RegistryView.Registry64, RegistryView.Registry32 })
            {
                try
                {
                    using var baseKey = RegistryKey.OpenBaseKey(hive, view);
                    using var uninstall = baseKey.OpenSubKey(
                        @"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall");
                    if (uninstall is null) continue;
                    foreach (var subKeyName in uninstall.GetSubKeyNames())
                    {
                        using var key = uninstall.OpenSubKey(subKeyName);
                        if (key is null) continue;
                        var name = key.GetValue("DisplayName") as string ?? "";
                        var version = key.GetValue("DisplayVersion") as string ?? "";
                        result.Add((name, version));
                    }
                }
                catch (SecurityException) { }
                catch (UnauthorizedAccessException) { }
                catch (IOException) { }
            }
        }

        return result;
    }
}
