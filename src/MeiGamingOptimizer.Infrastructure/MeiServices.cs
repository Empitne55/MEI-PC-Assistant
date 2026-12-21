using Microsoft.Extensions.DependencyInjection;
using MeiGamingOptimizer.Core.Contracts;
using MeiGamingOptimizer.Infrastructure.Autostart;
using MeiGamingOptimizer.Infrastructure.Backup;
using MeiGamingOptimizer.Infrastructure.Data;
using MeiGamingOptimizer.Infrastructure.Hardware;
using MeiGamingOptimizer.Infrastructure.Logging;
using MeiGamingOptimizer.Infrastructure.Monitoring;
using MeiGamingOptimizer.Infrastructure.Optimization;
using MeiGamingOptimizer.Infrastructure.Recommendations;
using MeiGamingOptimizer.Infrastructure.Reports;
using MeiGamingOptimizer.Infrastructure.Scanning;
using MeiGamingOptimizer.Infrastructure.Windows;

namespace MeiGamingOptimizer.Infrastructure;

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
        services.AddSingleton<IElevationService, ElevationService>();
        services.AddSingleton<IHardwareInfoService, WmiHardwareInfoService>();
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
