using Microsoft.Extensions.DependencyInjection;
using MeiPcAssistant.Core.Contracts;
using MeiPcAssistant.Infrastructure.Autostart;
using MeiPcAssistant.Infrastructure.Background;
using MeiPcAssistant.Infrastructure.Backup;
using MeiPcAssistant.Infrastructure.Catalog;
using MeiPcAssistant.Infrastructure.Data;
using MeiPcAssistant.Infrastructure.Drivers;
using MeiPcAssistant.Infrastructure.Hardware;
using MeiPcAssistant.Infrastructure.Logging;
using MeiPcAssistant.Infrastructure.Monitoring;
using MeiPcAssistant.Infrastructure.Optimization;
using MeiPcAssistant.Infrastructure.Recommendations;
using MeiPcAssistant.Infrastructure.Reports;
using MeiPcAssistant.Infrastructure.Scanning;
using MeiPcAssistant.Infrastructure.Scheduling;
using MeiPcAssistant.Infrastructure.Settings;
using MeiPcAssistant.Infrastructure.Updates;
using MeiPcAssistant.Infrastructure.Windows;

namespace MeiPcAssistant.Infrastructure;

/// <summary>Композиция зависимостей приложения (UI работает с минимальными правами).</summary>
public static class MeiServices
{
    public static IServiceProvider CreateServiceProvider()
    {
        var services = new ServiceCollection();
        services.AddSingleton(LogConfig.CreateLogger());

        services.AddSingleton<IAppDatabase>(_ =>
        {
            var db = new SqliteAppDatabase();
            db.Initialize();
            return db;
        });

        services.AddSingleton<IBackupService, BackupService>();
        services.AddSingleton<ISettingsService, JsonSettingsService>();
        services.AddSingleton<ISchedulerService, SchedulerService>();
        services.AddSingleton<IStartupRegistrationService, StartupRegistrationService>();
        services.AddSingleton<IBackgroundCheckService, BackgroundCheckService>();
        services.AddSingleton<IElevationService, ElevationService>();
        services.AddSingleton<IHardwareInfoService, WmiHardwareInfoService>();
        services.AddSingleton<IDeviceInventoryService, DeviceInventoryService>();
        services.AddSingleton<IDriverUpdateService, WindowsUpdateDriverService>();
        services.AddSingleton<IDriverSource, WindowsUpdateDriverSource>();
        services.AddSingleton<IDriverSource, NvidiaDriverSource>();
        services.AddSingleton<IDriverSource, AmdDriverSource>();
        services.AddSingleton<IDriverSource, AsusDriverSource>();
        services.AddSingleton<IDriverCenterService, DriverCenterService>();
        services.AddSingleton<IOfflineDriverService, OfflineDriverService>();
        services.AddSingleton<IExternalLinkService, ExternalLinkService>();
        services.AddSingleton<IAppUpdateService, GitHubAppUpdateService>();
        services.AddSingleton<ISoftwareCatalogService, SoftwareCatalogService>();
        services.AddSingleton<ISoftwareInstallService, SoftwareInstallService>();
        services.AddSingleton<IWindowsInfoService, WmiWindowsInfoService>();
        services.AddSingleton<IAutostartService, AutostartService>();
        services.AddSingleton<IMonitoringService, LibreHardwareMonitorService>();
        services.AddSingleton<ITweakService, RegistryTweakService>();
        services.AddSingleton<IRecommendationService, RecommendationService>();
        services.AddSingleton<IReportService, ReportService>();
        services.AddSingleton<IScanService, ScanService>();

        return services.BuildServiceProvider();
    }
}
