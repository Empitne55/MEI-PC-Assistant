using System.Collections.ObjectModel;
using System.IO;
using System.Windows;
using MeiPcAssistant.App.Themes;
using MeiPcAssistant.Core;
using MeiPcAssistant.Core.Contracts;
using MeiPcAssistant.Core.Enums;
using MeiPcAssistant.Core.Localization;
using MeiPcAssistant.Core.Models;

namespace MeiPcAssistant.App.ViewModels;

public sealed record LanguageOption(string Code, string DisplayName);

public sealed class ThemeOption : ViewModelBase
{
    public ThemeOption(string code) => Code = code;

    public string Code { get; }
    public string DisplayName => LocalizationManager.Instance.Get(
        Code == ThemeManager.Light ? "Theme_Light" : "Theme_Dark");

    protected override void OnLanguageChanged() => OnPropertyChanged(nameof(DisplayName));
    public override string ToString() => DisplayName;
}

public sealed class SettingsViewModel : ViewModelBase
{
    private readonly ISettingsService _settingsService;
    private readonly IAppUpdateService _updateService;
    private readonly IExternalLinkService _links;
    private readonly string _version;
    private LanguageOption _selectedLanguage;
    private ThemeOption _selectedTheme;
    private AppUpdateCheckResult? _lastUpdate;
    private bool _isUpdateBusy;
    private bool _updateAvailable;
    private string _latestVersion = "";
    private string _releaseNotes = "";
    private string _updateStatus = "";
    private string _updateStatusKey = "";
    private object?[] _updateStatusArgs = Array.Empty<object?>();

    public ObservableCollection<LanguageOption> Languages { get; } = new()
    {
        new(LocalizationManager.Russian, LocalizationManager.Instance.Get("Language_Russian")),
        new(LocalizationManager.English, LocalizationManager.Instance.Get("Language_English"))
    };

    public ObservableCollection<ThemeOption> Themes { get; } = new()
    {
        new(ThemeManager.Dark),
        new(ThemeManager.Light)
    };

    public BackgroundViewModel Background { get; }

    public LanguageOption SelectedLanguage
    {
        get => _selectedLanguage;
        set
        {
            if (!SetProperty(ref _selectedLanguage, value) || value is null) return;
            LocalizationManager.Instance.SetLanguage(value.Code);
            var settings = _settingsService.Load();
            settings.Language = value.Code;
            _settingsService.Save(settings);
            App.SyncInstallerLanguage(value.Code);
        }
    }

    public ThemeOption SelectedTheme
    {
        get => _selectedTheme;
        set
        {
            if (!SetProperty(ref _selectedTheme, value) || value is null) return;
            ThemeManager.Apply(value.Code);
            var settings = _settingsService.Load();
            settings.Theme = value.Code;
            _settingsService.Save(settings);
        }
    }

    public string Version => _version;
    public string DatabasePath => Path.Combine(AppPaths.DataDirectory, "mei.db");
    public string LogPath => Path.Combine(AppPaths.DataDirectory, "logs");
    public string UpdateStatus
    {
        get => _updateStatus;
        private set => SetProperty(ref _updateStatus, value);
    }
    public bool IsUpdateBusy
    {
        get => _isUpdateBusy;
        private set
        {
            if (!SetProperty(ref _isUpdateBusy, value)) return;
            OnPropertyChanged(nameof(CanCheckUpdate));
            OnPropertyChanged(nameof(CanInstallUpdate));
        }
    }
    public bool CanCheckUpdate => !IsUpdateBusy;
    public bool UpdateAvailable
    {
        get => _updateAvailable;
        private set
        {
            if (SetProperty(ref _updateAvailable, value))
                OnPropertyChanged(nameof(CanInstallUpdate));
        }
    }
    public string LatestVersion { get => _latestVersion; private set => SetProperty(ref _latestVersion, value); }
    public string ReleaseNotes { get => _releaseNotes; private set => SetProperty(ref _releaseNotes, value); }
    public bool CanInstallUpdate =>
        !IsUpdateBusy && _updateAvailable && _lastUpdate is not null
        && !string.IsNullOrWhiteSpace(_lastUpdate.InstallerDownloadUrl)
        && !string.IsNullOrWhiteSpace(_lastUpdate.ExpectedSha256);

    public AsyncRelayCommand CheckUpdateCommand { get; }
    public AsyncRelayCommand InstallUpdateCommand { get; }
    public RelayCommand OpenReleasePageCommand { get; }
    public RelayCommand OpenReleasesPageCommand { get; }

    public SettingsViewModel(
        ISettingsService settingsService,
        IAppUpdateService updateService,
        IExternalLinkService links,
        BackgroundViewModel background)
    {
        _settingsService = settingsService;
        _updateService = updateService;
        _links = links;
        Background = background;
        var settings = settingsService.Load();
        var code = string.IsNullOrWhiteSpace(settings.Language)
            ? LocalizationManager.Instance.CurrentLanguage
            : LocalizationManager.NormalizeLanguageCode(settings.Language);
        _selectedLanguage = Languages.First(l => l.Code == code);
        _selectedTheme = Themes.First(t => t.Code == ThemeManager.Normalize(settings.Theme));
        _version = typeof(SettingsViewModel).Assembly.GetName().Version?.ToString(3) ?? "0.1.0";
        ThemeManager.ThemeChanged += OnThemeChanged;

        CheckUpdateCommand = new AsyncRelayCommand(CheckUpdateAsync);
        InstallUpdateCommand = new AsyncRelayCommand(InstallUpdateAsync);
        OpenReleasePageCommand = new RelayCommand(OpenReleasePage);
        OpenReleasesPageCommand = new RelayCommand(() => OpenLink(ApplicationLinks.ReleasesPage));

        if (settings.LastUpdateResult == "failed")
            SetUpdateStatus("Update_LastInstallFailed", settings.LastUpdateVersion);
        else if (settings.LastUpdateResult == "installed")
            SetUpdateStatus("Update_LastInstallInstalled", settings.LastUpdateVersion);
    }

    private void OnThemeChanged(object? sender, EventArgs e)
    {
        var option = Themes.FirstOrDefault(t => t.Code == ThemeManager.Current);
        if (option is null || ReferenceEquals(_selectedTheme, option)) return;
        _selectedTheme = option;
        OnPropertyChanged(nameof(SelectedTheme));
    }

    private async Task CheckUpdateAsync()
    {
        if (IsUpdateBusy) return;
        IsUpdateBusy = true;
        SetUpdateStatus("Update_Checking");
        try
        {
            var result = await _updateService.CheckAsync(Version);
            _lastUpdate = result;
            if (!result.Succeeded)
            {
                UpdateAvailable = false;
                LatestVersion = "";
                ReleaseNotes = "";
                SetUpdateStatus("Update_CheckFailed", result.Error);
                return;
            }

            if (result.NoReleasePublished)
            {
                UpdateAvailable = false;
                LatestVersion = "";
                ReleaseNotes = "";
                SetUpdateStatus("Update_NoRelease", Version);
                return;
            }

            LatestVersion = result.LatestVersion;
            ReleaseNotes = result.ReleaseNotes;
            UpdateAvailable = result.IsUpdateAvailable;
            if (!result.IsUpdateAvailable)
            {
                SetUpdateStatus("Update_UpToDate", Version);
            }
            else if (string.IsNullOrWhiteSpace(result.InstallerDownloadUrl)
                     || string.IsNullOrWhiteSpace(result.ExpectedSha256))
            {
                SetUpdateStatus("Update_FoundManual", result.LatestVersion);
            }
            else
            {
                SetUpdateStatus("Update_Found", result.LatestVersion);
            }
        }
        catch (Exception ex)
        {
            SetUpdateStatus("Update_CheckFailed", ex.Message);
        }
        finally
        {
            IsUpdateBusy = false;
            OnPropertyChanged(nameof(CanInstallUpdate));
        }
    }

    private async Task InstallUpdateAsync()
    {
        if (_lastUpdate is null || !_lastUpdate.IsUpdateAvailable || IsUpdateBusy) return;
        var L = LocalizationManager.Instance;
        if (string.IsNullOrWhiteSpace(_lastUpdate.InstallerDownloadUrl)
            || string.IsNullOrWhiteSpace(_lastUpdate.ExpectedSha256))
        {
            SetUpdateStatus("Update_ManualOnly");
            return;
        }

        var confirm = MessageBox.Show(
            L.Format("Update_ConfirmDownload", _lastUpdate.LatestVersion),
            L.Get("Update_Title"),
            MessageBoxButton.YesNo,
            MessageBoxImage.Question);
        if (confirm != MessageBoxResult.Yes) return;

        IsUpdateBusy = true;
        var pendingSaved = false;
        try
        {
            SetUpdateStatus("Update_Downloading", 0);
            var progress = new Progress<double>(p =>
                SetUpdateStatus("Update_Downloading", (int)(p * 100)));
            var downloaded = await _updateService.DownloadAndVerifyAsync(_lastUpdate, progress);
            if (!downloaded.Succeeded)
            {
                SetUpdateStatus("Update_DownloadFailed", downloaded.Error);
                return;
            }

            if (downloaded.SignatureStatus is UpdateSignatureStatus.Unsigned or UpdateSignatureStatus.Error)
            {
                var warningKey = downloaded.SignatureStatus == UpdateSignatureStatus.Unsigned
                    ? "Update_UnsignedWarning"
                    : "Update_SignatureErrorWarning";
                var answer = MessageBox.Show(
                    L.Get(warningKey),
                    L.Get("Update_Title"),
                    MessageBoxButton.YesNo,
                    MessageBoxImage.Warning);
                if (answer != MessageBoxResult.Yes)
                {
                    SetUpdateStatus("Update_Cancelled");
                    return;
                }
            }
            else if (downloaded.SignatureStatus == UpdateSignatureStatus.Invalid)
            {
                SetUpdateStatus("Update_DownloadFailed", L.Get("Update_ErrorSignature"));
                return;
            }

            var installConfirm = MessageBox.Show(
                L.Format("Update_ConfirmInstall", _lastUpdate.LatestVersion),
                L.Get("Update_Title"),
                MessageBoxButton.YesNo,
                MessageBoxImage.Question);
            if (installConfirm != MessageBoxResult.Yes)
            {
                SetUpdateStatus("Update_Cancelled");
                return;
            }

            var settings = _settingsService.Load();
            settings.PendingUpdateVersion = _lastUpdate.LatestVersion;
            settings.PendingUpdateInstallerPath = downloaded.InstallerPath;
            settings.PendingUpdateStartedUnix = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
            settings.LastUpdateResult = "";
            settings.LastUpdateVersion = _lastUpdate.LatestVersion;
            _settingsService.Save(settings);
            pendingSaved = true;

            if (!_updateService.LaunchInstaller(downloaded.InstallerPath, out var error))
            {
                settings.PendingUpdateVersion = "";
                settings.PendingUpdateInstallerPath = "";
                settings.PendingUpdateStartedUnix = 0;
                _settingsService.Save(settings);
                pendingSaved = false;
                SetUpdateStatus("Update_InstallFailed", error);
                return;
            }

            SetUpdateStatus("Update_Installing");
            MeiPcAssistant.App.App.ShutdownForUpdate();
        }
        catch (Exception ex)
        {
            if (pendingSaved)
            {
                try
                {
                    var settings = _settingsService.Load();
                    settings.PendingUpdateVersion = "";
                    settings.PendingUpdateInstallerPath = "";
                    settings.PendingUpdateStartedUnix = 0;
                    _settingsService.Save(settings);
                }
                catch
                {
                    // Ошибка сохранения уже будет отражена статусом ниже.
                }
            }
            SetUpdateStatus("Update_InstallFailed", ex.Message);
        }
        finally
        {
            IsUpdateBusy = false;
        }
    }

    private void OpenReleasePage()
    {
        var url = _lastUpdate?.ReleasePageUrl;
        if (string.IsNullOrWhiteSpace(url)) url = ApplicationLinks.ReleasesPage;
        OpenLink(url);
    }

    private void OpenLink(string url)
    {
        if (!_links.Open(url))
            SetUpdateStatus("Update_OpenLinkFailed");
    }

    private void SetUpdateStatus(string key, params object?[] args)
    {
        _updateStatusKey = key;
        _updateStatusArgs = args;
        UpdateStatus = args.Length == 0
            ? LocalizationManager.Instance.Get(key)
            : LocalizationManager.Instance.Format(key, args);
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

        if (!string.IsNullOrWhiteSpace(_updateStatusKey))
        {
            UpdateStatus = _updateStatusArgs.Length == 0
                ? LocalizationManager.Instance.Get(_updateStatusKey)
                : LocalizationManager.Instance.Format(_updateStatusKey, _updateStatusArgs);
        }
    }
}
