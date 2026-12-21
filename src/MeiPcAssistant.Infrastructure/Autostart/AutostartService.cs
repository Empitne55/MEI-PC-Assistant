using System.Diagnostics;
using Microsoft.Win32;
using MeiPcAssistant.Core.Autostart;
using MeiPcAssistant.Core.Contracts;
using MeiPcAssistant.Core.Diagnostics;
using MeiPcAssistant.Core.Enums;
using MeiPcAssistant.Core.Localization;
using MeiPcAssistant.Core.Models;

namespace MeiPcAssistant.Infrastructure.Autostart;

public sealed class AutostartService : IAutostartService
{
    private const string RunPath = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Run";
    private const string ApprovalBasePath = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved";
    private const string ApprovalRunPath = ApprovalBasePath + @"\Run";
    private const string ApprovalRun32Path = ApprovalBasePath + @"\Run32";
    private const string ApprovalStartupFolderPath = ApprovalBasePath + @"\StartupFolder";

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

    private readonly IElevationService _elevation;

    public AutostartService(IElevationService elevation)
    {
        _elevation = elevation;
    }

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
            var hiveName = HiveName(hive);
            var approvalPath = view == RegistryView.Registry32 ? ApprovalRun32Path : ApprovalRunPath;
            foreach (var name in key.GetValueNames())
            {
                var command = key.GetValue(name)?.ToString() ?? "";
                list.Add(new AutostartEntry
                {
                    Name = name,
                    Command = command,
                    Location = hiveName + @"\" + RunPath,
                    Source = AutostartSource.Registry,
                    Enabled = ReadApprovalEnabled(hiveName, approvalPath, name),
                    IsPerUser = isPerUser,
                    ApprovalHive = hiveName,
                    ApprovalPath = approvalPath,
                    ApprovalValueName = name,
                    RequiresElevation = !isPerUser,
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
        var hiveName = isPerUser ? "HKCU" : "HKLM";
        foreach (var file in Directory.EnumerateFiles(folder))
        {
            // desktop.ini — служебный файл папки, а не элемент автозагрузки.
            if (string.Equals(Path.GetFileName(file), "desktop.ini", StringComparison.OrdinalIgnoreCase))
                continue;
            if (!LaunchableExtensions.Contains(Path.GetExtension(file)))
                continue;
            var fileName = Path.GetFileName(file);
            list.Add(new AutostartEntry
            {
                Name = Path.GetFileNameWithoutExtension(file),
                Command = file,
                Location = folder,
                Source = AutostartSource.StartupFolder,
                Enabled = ReadApprovalEnabled(hiveName, ApprovalStartupFolderPath, fileName),
                IsPerUser = isPerUser,
                ApprovalHive = hiveName,
                ApprovalPath = ApprovalStartupFolderPath,
                ApprovalValueName = fileName,
                RequiresElevation = !isPerUser,
                Publisher = TryGetPublisher(file),
                Description = TryGetFileDescription(file)
            });
        }
    }

    public async Task<OperationResult> SetEnabledAsync(AutostartEntry entry, bool enabled, CancellationToken ct = default)
    {
        var L = LocalizationManager.Instance;
        if (entry == null || string.IsNullOrWhiteSpace(entry.ApprovalHive) ||
            string.IsNullOrWhiteSpace(entry.ApprovalPath) || string.IsNullOrWhiteSpace(entry.ApprovalValueName))
            return OperationResult.Fail(L.Get("Auto_Status_Unsupported"));

        try
        {
            ct.ThrowIfCancellationRequested();
            var existing = ReadApprovalRecord(entry.ApprovalHive, entry.ApprovalPath, entry.ApprovalValueName);
            var record = StartupApproval.CreateRecord(existing, enabled);

            if (entry.RequiresElevation)
            {
                var args = new[]
                {
                    "set", entry.ApprovalHive, entry.ApprovalPath, entry.ApprovalValueName,
                    "Binary", Convert.ToBase64String(record)
                };
                var elevated = await _elevation.RunElevatedAsync(args, ct).ConfigureAwait(false);
                if (!elevated)
                    return OperationResult.Fail(L.Get("Auto_Status_AdminRequired"));
            }
            else
            {
                using var baseKey = RegistryKey.OpenBaseKey(ParseHive(entry.ApprovalHive), RegistryView.Registry64);
                using var key = baseKey.CreateSubKey(entry.ApprovalPath, true);
                if (key == null)
                    return OperationResult.Fail(L.Format("Auto_Status_ToggleError", entry.Name, "Registry key unavailable"));
                key.SetValue(entry.ApprovalValueName, record, RegistryValueKind.Binary);
            }

            var actual = ReadApprovalRecord(entry.ApprovalHive, entry.ApprovalPath, entry.ApprovalValueName);
            if (StartupApproval.IsEnabled(actual) != enabled)
                return OperationResult.Fail(L.Format("Auto_Status_VerifyFailed", entry.Name));

            var messageKey = enabled ? "Auto_Status_Enabled" : "Auto_Status_Disabled";
            return OperationResult.Ok(L.Format(messageKey, entry.Name), verified: true);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            Serilog.Log.Warning(ex, "Autostart toggle failed for {Name}", entry.Name);
            return OperationResult.Fail(L.Format("Auto_Status_ToggleError", entry.Name, ex.Message));
        }
    }

    private static string HiveName(RegistryHive hive) =>
        hive == RegistryHive.CurrentUser ? "HKCU" : "HKLM";

    private static RegistryHive ParseHive(string hiveName) =>
        string.Equals(hiveName, "HKCU", StringComparison.OrdinalIgnoreCase)
            ? RegistryHive.CurrentUser
            : RegistryHive.LocalMachine;

    private static byte[]? ReadApprovalRecord(string hiveName, string path, string valueName)
    {
        try
        {
            using var baseKey = RegistryKey.OpenBaseKey(ParseHive(hiveName), RegistryView.Registry64);
            using var key = baseKey.OpenSubKey(path, false);
            return key?.GetValue(valueName) as byte[];
        }
        catch
        {
            return null;
        }
    }

    private static bool ReadApprovalEnabled(string hiveName, string path, string valueName) =>
        StartupApproval.IsEnabled(ReadApprovalRecord(hiveName, path, valueName));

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
