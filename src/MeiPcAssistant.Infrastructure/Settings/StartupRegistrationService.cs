using Microsoft.Win32;
using MeiPcAssistant.Core.Contracts;
using MeiPcAssistant.Core.Models;
using MeiPcAssistant.Core.Scheduling;
using Serilog;

namespace MeiPcAssistant.Infrastructure.Settings;

/// <summary>Управляет записями HKCU\...\Run для автозагрузки.</summary>
public sealed class StartupRegistrationService : IStartupRegistrationService
{
    private const string RunKeyPath = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string AppValueName = "MeiPcAssistant";
    private const string CheckValueName = "MeiPcAssistant-BackgroundCheck";

    private readonly ILogger _logger;

    public StartupRegistrationService(ILogger logger) => _logger = logger;

    public StartupApplyResult Apply(AppSettings settings)
    {
        try
        {
            var executable = Environment.ProcessPath;
            if (string.IsNullOrWhiteSpace(executable))
                return new StartupApplyResult
                {
                    Succeeded = false,
                    Error = "Executable path is unavailable."
                };

            using var key = Registry.CurrentUser.CreateSubKey(RunKeyPath, true);
            if (key is null)
                return new StartupApplyResult
                {
                    Succeeded = false,
                    Error = "Run registry key is unavailable."
                };

            SetValue(
                key,
                AppValueName,
                settings.AutoStartWithWindows,
                $"\"{executable}\" --tray --skip-elevation-prompt");

            SetValue(
                key,
                CheckValueName,
                settings.RunCheckOnLogon && settings.AutoMonitoringEnabled && !settings.PauseMonitoring,
                $"\"{executable}\" {SchedulerCommandBuilder.BackgroundArgument}");

            return new StartupApplyResult { Succeeded = true };
        }
        catch (Exception ex)
        {
            _logger.Warning(ex, "Failed to update startup registrations");
            return new StartupApplyResult { Succeeded = false, Error = ex.Message };
        }
    }

    private static void SetValue(
        RegistryKey key,
        string name,
        bool enabled,
        string value)
    {
        if (enabled)
            key.SetValue(name, value, RegistryValueKind.String);
        else
            key.DeleteValue(name, throwOnMissingValue: false);
    }
}
