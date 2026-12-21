using System.Diagnostics;
using Microsoft.Win32;
using MeiGamingOptimizer.Core.Contracts;
using MeiGamingOptimizer.Core.Enums;
using MeiGamingOptimizer.Core.Models;

namespace MeiGamingOptimizer.Infrastructure.Autostart;

public sealed class AutostartService : IAutostartService
{
    private const string RunPath = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Run";

    /// <summary>Расширения файлов, которые реально могут запускаться из папки автозагрузки.</summary>
    private static readonly HashSet<string> LaunchableExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".lnk", ".exe", ".bat", ".cmd", ".com", ".vbs", ".js", ".url", ".scr"
    };

    private static readonly (RegistryHive Hive, RegistryView View, bool IsPerUser)[] RunKeys =
    {
        (RegistryHive.LocalMachine, RegistryView.Registry64, false),
        (RegistryHive.LocalMachine, RegistryView.Registry32, false),
        (RegistryHive.CurrentUser, RegistryView.Registry64, true),
    };

    public Task<List<AutostartEntry>> GetAutostartEntriesAsync(CancellationToken ct = default)
    {
        return Task.Run(() =>
        {
            ct.ThrowIfCancellationRequested();
            var list = new List<AutostartEntry>();
            foreach (var (hive, view, isPerUser) in RunKeys)
                ReadRunKey(list, hive, view, isPerUser);
            ReadStartupFolders(list);
            return list;
        }, ct);
    }

    private static void ReadRunKey(List<AutostartEntry> list, RegistryHive hive, RegistryView view, bool isPerUser)
    {
        try
        {
            using var baseKey = RegistryKey.OpenBaseKey(hive, view);
            using var key = baseKey.OpenSubKey(RunPath);
            if (key == null) return;
            foreach (var name in key.GetValueNames())
            {
                var command = key.GetValue(name)?.ToString() ?? "";
                list.Add(new AutostartEntry
                {
                    Name = name,
                    Command = command,
                    Location = (hive == RegistryHive.CurrentUser ? "HKCU" : "HKLM") + @"\" + RunPath,
                    Source = AutostartSource.Registry,
                    Enabled = true,
                    IsPerUser = isPerUser,
                    Publisher = TryGetPublisher(command),
                    Description = TryGetFileDescription(command)
                });
            }
        }
        catch { }
    }

    private static void ReadStartupFolders(List<AutostartEntry> list)
    {
        AddFolder(list, Environment.GetFolderPath(Environment.SpecialFolder.Startup), true);
        AddFolder(list, Environment.GetFolderPath(Environment.SpecialFolder.CommonStartup), false);
    }

    private static void AddFolder(List<AutostartEntry> list, string folder, bool isPerUser)
    {
        if (string.IsNullOrEmpty(folder) || !Directory.Exists(folder)) return;
        foreach (var file in Directory.EnumerateFiles(folder))
        {
            // desktop.ini — служебный файл папки, а не элемент автозагрузки.
            if (string.Equals(Path.GetFileName(file), "desktop.ini", StringComparison.OrdinalIgnoreCase))
                continue;
            if (!LaunchableExtensions.Contains(Path.GetExtension(file)))
                continue;
            list.Add(new AutostartEntry
            {
                Name = Path.GetFileNameWithoutExtension(file),
                Command = file,
                Location = folder,
                Source = AutostartSource.StartupFolder,
                Enabled = true,
                IsPerUser = isPerUser,
                Publisher = TryGetPublisher(file),
                Description = TryGetFileDescription(file)
            });
        }
    }

    private static string? TryGetPublisher(string command)
    {
        var path = ExtractExe(command);
        if (path == null) return null;
        try { return FileVersionInfo.GetVersionInfo(path).CompanyName; } catch { return null; }
    }

    private static string? TryGetFileDescription(string command)
    {
        var path = ExtractExe(command);
        if (path == null) return null;
        try { return FileVersionInfo.GetVersionInfo(path).FileDescription; } catch { return null; }
    }

    private static string? ExtractExe(string command)
    {
        if (string.IsNullOrWhiteSpace(command)) return null;
        var trimmed = command.Trim().Trim('"');
        if (trimmed.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) && File.Exists(trimmed))
            return trimmed;

        foreach (var part in command.Split(' ', StringSplitOptions.RemoveEmptyEntries))
        {
            var token = part.Trim('"');
            if (!token.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)) continue;
            if (File.Exists(token)) return token;
            var full = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "System32", token);
            if (File.Exists(full)) return full;
            return token;
        }
        return null;
    }
}
