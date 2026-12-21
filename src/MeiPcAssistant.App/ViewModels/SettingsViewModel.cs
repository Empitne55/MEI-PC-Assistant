using System.Collections.ObjectModel;
using System.IO;
using MeiPcAssistant.Core;
using MeiPcAssistant.Core.Contracts;
using MeiPcAssistant.Core.Localization;
using MeiPcAssistant.Core.Models;

namespace MeiPcAssistant.App.ViewModels;

public sealed record LanguageOption(string Code, string DisplayName);

public sealed class SettingsViewModel : ViewModelBase
{
    private readonly ISettingsService _settingsService;
    private readonly AppSettings _settings;
    private readonly string _version;
    private LanguageOption _selectedLanguage;

    public ObservableCollection<LanguageOption> Languages { get; } = new()
    {
        new(LocalizationManager.Russian, LocalizationManager.Instance.Get("Language_Russian")),
        new(LocalizationManager.English, LocalizationManager.Instance.Get("Language_English"))
    };

    public LanguageOption SelectedLanguage
    {
        get => _selectedLanguage;
        set
        {
            if (!SetProperty(ref _selectedLanguage, value) || value is null) return;
            LocalizationManager.Instance.SetLanguage(value.Code);
            _settings.Language = value.Code;
            _settingsService.Save(_settings);
        }
    }

    public string Version => _version;
    public string DatabasePath => Path.Combine(AppPaths.DataDirectory, "mei.db");
    public string LogPath => Path.Combine(AppPaths.DataDirectory, "logs");

    public SettingsViewModel(ISettingsService settingsService)
    {
        _settingsService = settingsService;
        _settings = settingsService.Load();
        var code = string.IsNullOrWhiteSpace(_settings.Language)
            ? LocalizationManager.Instance.CurrentLanguage
            : LocalizationManager.NormalizeLanguageCode(_settings.Language);
        _selectedLanguage = Languages.First(l => l.Code == code);
        _version = typeof(SettingsViewModel).Assembly.GetName().Version?.ToString(3) ?? "0.1.0";
    }

    protected override void OnLanguageChanged()
    {
        var code = LocalizationManager.Instance.CurrentLanguage;
        var option = Languages.FirstOrDefault(l => l.Code == code);
        if (option is not null && !ReferenceEquals(_selectedLanguage, option))
        {
            _selectedLanguage = option;
            OnPropertyChanged(nameof(SelectedLanguage));
        }
    }
}
