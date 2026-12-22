using System.ComponentModel;
using System.Collections.ObjectModel;
using Microsoft.Extensions.DependencyInjection;
using MeiPcAssistant.App.Themes;
using MeiPcAssistant.Core.Contracts;
using MeiPcAssistant.Core.Localization;

namespace MeiPcAssistant.App.ViewModels;

public sealed class NavItem : INotifyPropertyChanged
{
    public NavItem(string titleKey, string glyph, ViewModelBase page)
    {
        TitleKey = titleKey;
        Glyph = glyph;
        Page = page;
        LocalizationManager.Instance.LanguageChanged += (_, _) =>
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Title)));
    }

    public string TitleKey { get; }
    public string Glyph { get; }
    public ViewModelBase Page { get; }
    public string Title => LocalizationManager.Instance.Get(TitleKey);
    public event PropertyChangedEventHandler? PropertyChanged;
    public override string ToString() => Title;
}

public sealed class MainViewModel : ViewModelBase
{
    private NavItem _selected = null!;
    private object _currentPage = null!;
    private readonly ISettingsService _settingsService;

    public ObservableCollection<NavItem> NavItems { get; } = new();

    public string FooterVersion =>
        LocalizationManager.Instance.Format(
            "Footer_Version",
        typeof(MainViewModel).Assembly.GetName().Version?.ToString(3) ?? "0.1.3");

    public object CurrentPage
    {
        get => _currentPage;
        private set => SetProperty(ref _currentPage, value);
    }

    public NavItem Selected
    {
        get => _selected;
        set
        {
            if (SetProperty(ref _selected, value) && value != null)
            {
                CurrentPage = value.Page;
                if (value.Page is HistoryViewModel history)
                    history.RefreshCommand.Execute(null);
            }
        }
    }

    public string ThemeGlyph =>
        ThemeManager.Current == ThemeManager.Light ? "\uE706" : "\uE708";

    public string ThemeTooltip => LocalizationManager.Instance.Get("Theme_Toggle");

    public RelayCommand ToggleThemeCommand { get; }

    public MainViewModel(IServiceProvider services)
    {
        var scan = services.GetRequiredService<IScanService>();
        var report = services.GetRequiredService<IReportService>();
        var db = services.GetRequiredService<IAppDatabase>();
        var recommendations = services.GetRequiredService<IRecommendationService>();
        var settings = services.GetRequiredService<ISettingsService>();
        _settingsService = settings;
        var tweaks = services.GetRequiredService<ITweakService>();
        var monitor = services.GetRequiredService<IMonitoringService>();
        var autostart = services.GetRequiredService<IAutostartService>();
        var deviceInventory = services.GetRequiredService<IDeviceInventoryService>();
        var driverCenter = services.GetRequiredService<IDriverCenterService>();
        var offlineDrivers = services.GetRequiredService<IOfflineDriverService>();
        var hardwareInfo = services.GetRequiredService<IHardwareInfoService>();
        var windowsInfo = services.GetRequiredService<IWindowsInfoService>();
        var links = services.GetRequiredService<IExternalLinkService>();
        var catalog = services.GetRequiredService<ISoftwareCatalogService>();
        var softwareInstall = services.GetRequiredService<ISoftwareInstallService>();
        var scheduler = services.GetRequiredService<ISchedulerService>();
        var startup = services.GetRequiredService<IStartupRegistrationService>();
        var appUpdates = services.GetRequiredService<IAppUpdateService>();
        ToggleThemeCommand = new RelayCommand(ToggleTheme);
        ThemeManager.ThemeChanged += (_, _) =>
        {
            OnPropertyChanged(nameof(ThemeGlyph));
            OnPropertyChanged(nameof(ThemeTooltip));
        };

        var diagnostics = new DiagnosticsViewModel(scan, report, db, recommendations);
        var home = new HomeViewModel(diagnostics, db);
        home.OpenDiagnostics = () => Selected = NavItems[1];
        var drivers = new DriversViewModel(deviceInventory, driverCenter, offlineDrivers, hardwareInfo, windowsInfo, links);
        var background = new BackgroundViewModel(settings, scheduler, startup);

        NavItems.Add(new NavItem("Nav_Home", "⌂", home));
        NavItems.Add(new NavItem("Nav_Diagnostics", "▣", diagnostics));
        NavItems.Add(new NavItem("Nav_Drivers", "⤓", drivers));
        NavItems.Add(new NavItem("Nav_Catalog", "▦",
            new SoftwareCatalogViewModel(catalog, softwareInstall, links)));
        NavItems.Add(new NavItem("Nav_Optimization", "⚙", new OptimizationViewModel(tweaks)));
        NavItems.Add(new NavItem("Nav_Monitoring", "◉", new MonitoringViewModel(monitor)));
        NavItems.Add(new NavItem("Nav_Autostart", "▶", new AutostartViewModel(autostart)));
        NavItems.Add(new NavItem("Nav_History", "↺", new HistoryViewModel(db, tweaks)));
        NavItems.Add(new NavItem("Nav_Community", "✦", new CommunityViewModel(links)));
        NavItems.Add(new NavItem("Nav_Support", "♥", new SupportViewModel(links)));
        NavItems.Add(new NavItem("Nav_Settings", "☰",
            new SettingsViewModel(settings, appUpdates, links, background)));

        home.OpenDiagnostics = () => Selected = NavItems.First(n => n.TitleKey == "Nav_Diagnostics");
        home.OpenMonitoring = () => Selected = NavItems.First(n => n.TitleKey == "Nav_Monitoring");
        home.OpenDrivers = () => Selected = NavItems.First(n => n.TitleKey == "Nav_Drivers");
        home.OpenOptimization = () => Selected = NavItems.First(n => n.TitleKey == "Nav_Optimization");
        home.OpenHistory = () => Selected = NavItems.First(n => n.TitleKey == "Nav_History");
        home.OpenSettings = () => Selected = NavItems.First(n => n.TitleKey == "Nav_Settings");

        Selected = NavItems[0];
    }

    private void ToggleTheme()
    {
        var next = ThemeManager.Current == ThemeManager.Light ? ThemeManager.Dark : ThemeManager.Light;
        ThemeManager.Apply(next);
        var settings = _settingsService.Load();
        settings.Theme = next;
        _settingsService.Save(settings);
    }

    public void OpenDrivers(bool checkNow = false)
    {
        Selected = NavItems.First(n => n.TitleKey == "Nav_Drivers");
        if (checkNow && Selected.Page is DriversViewModel drivers)
            _ = drivers.CheckUpdatesAsync();
    }

    public void OpenSettings()
    {
        Selected = NavItems.First(n => n.TitleKey == "Nav_Settings");
    }

    protected override void OnLanguageChanged()
    {
        OnPropertyChanged(nameof(FooterVersion));
        OnPropertyChanged(nameof(ThemeTooltip));
    }
}
