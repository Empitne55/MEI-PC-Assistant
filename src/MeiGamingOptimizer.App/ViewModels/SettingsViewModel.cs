using MeiGamingOptimizer.Core;
using System.IO;

namespace MeiGamingOptimizer.App.ViewModels;

public sealed class SettingsViewModel : ViewModelBase
{
    public string Language { get; } = "Русский";
    public string Version { get; } = "0.1.0 (MVP)";
    public string DatabasePath { get; }
    public string LogPath { get; }

    public SettingsViewModel()
    {
        DatabasePath = Path.Combine(AppPaths.DataDirectory, "mei.db");
        LogPath = Path.Combine(AppPaths.DataDirectory, "logs");
    }
}
