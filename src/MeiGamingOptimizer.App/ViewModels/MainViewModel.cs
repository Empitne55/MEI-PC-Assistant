using System.Collections.ObjectModel;
using Microsoft.Extensions.DependencyInjection;
using MeiGamingOptimizer.Core.Contracts;

namespace MeiGamingOptimizer.App.ViewModels;

public sealed record NavItem(string Title, string Glyph, ViewModelBase Page);

public sealed class MainViewModel : ViewModelBase
{
    private NavItem _selected = null!;
    private object _currentPage = null!;

    public ObservableCollection<NavItem> NavItems { get; } = new();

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
                CurrentPage = value.Page;
        }
    }

    public MainViewModel(IServiceProvider services)
    {
        var scan = services.GetRequiredService<IScanService>();
        var report = services.GetRequiredService<IReportService>();
        var db = services.GetRequiredService<IAppDatabase>();
        var tweaks = services.GetRequiredService<ITweakService>();
        var monitor = services.GetRequiredService<IMonitoringService>();
        var autostart = services.GetRequiredService<IAutostartService>();

        var diagnostics = new DiagnosticsViewModel(scan, report, db);
        var home = new HomeViewModel(diagnostics, db);
        home.OpenDiagnostics = () => Selected = NavItems[1];

        NavItems.Add(new NavItem("Главная", "⌂", home));
        NavItems.Add(new NavItem("Диагностика ПК", "▣", diagnostics));
        NavItems.Add(new NavItem("Оптимизация Windows", "⚙", new OptimizationViewModel(tweaks)));
        NavItems.Add(new NavItem("Мониторинг", "◉", new MonitoringViewModel(monitor)));
        NavItems.Add(new NavItem("Автозагрузка", "▶", new AutostartViewModel(autostart)));
        NavItems.Add(new NavItem("История изменений", "↺", new HistoryViewModel(db, tweaks)));
        NavItems.Add(new NavItem("Настройки", "☰", new SettingsViewModel()));

        Selected = NavItems[0];
    }
}
