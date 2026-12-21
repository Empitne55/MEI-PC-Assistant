using System.IO;
using System.Text;
using System.Windows;
using System.Windows.Threading;
using MeiPcAssistant.App.ViewModels;
using MeiPcAssistant.Core;
using MeiPcAssistant.Core.Contracts;
using MeiPcAssistant.Core.Localization;
using MeiPcAssistant.Infrastructure;
using MeiPcAssistant.Infrastructure.Monitoring;
using Microsoft.Extensions.DependencyInjection;

namespace MeiPcAssistant.App;

public partial class App : Application
{
    public static IServiceProvider Services { get; private set; } = null!;

    private static bool _selfTest;
    private static bool _selfTestMonitoring;
    private static bool _selfTestDrivers;
    private static bool _selfTestCatalog;
    private static string? _languageArg;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        ParseArgs(e.Args);
        RegisterGlobalExceptionHandlers();
        Services = MeiServices.CreateServiceProvider();
        InitializeLocalization(Services);

        if (_selfTest)
        {
            RunSelfTest(Services);
            return;
        }

        if (_selfTestMonitoring)
        {
            RunSelfTestMonitoring();
            return;
        }

        if (_selfTestDrivers)
        {
            RunSelfTestDrivers(Services);
            return;
        }

        if (_selfTestCatalog)
        {
            RunSelfTestCatalog(Services);
            return;
        }

        var window = new MainWindow(Services);
        var viewModel = new MainViewModel(Services);
        window.DataContext = viewModel;
        MainWindow = window;
        window.Show();
    }

    private static void ParseArgs(string[] args)
    {
        for (var i = 0; i < args.Length; i++)
        {
            switch (args[i])
            {
                case "--data-dir" when i + 1 < args.Length:
                    AppPaths.SetDataDirectory(args[++i]);
                    break;
                case "--reports-dir" when i + 1 < args.Length:
                    AppPaths.SetReportsDirectory(args[++i]);
                    break;
                case "--self-test":
                    _selfTest = true;
                    break;
                case "--self-test-monitoring":
                    _selfTestMonitoring = true;
                    break;
                case "--self-test-drivers":
                    _selfTestDrivers = true;
                    break;
                case "--self-test-catalog":
                    _selfTestCatalog = true;
                    break;
                case "--lang" when i + 1 < args.Length:
                    _languageArg = args[++i];
                    break;
            }
        }
    }

    /// <summary>
    /// Язык интерфейса: --lang от установщика, затем сохранённый выбор, затем язык Windows
    /// (ru → ru, иначе en). Выбор сохраняется в settings.json.
    /// </summary>
    private static void InitializeLocalization(IServiceProvider services)
    {
        var settingsService = services.GetRequiredService<ISettingsService>();
        var settings = settingsService.Load();
        var language = !string.IsNullOrWhiteSpace(_languageArg)
            ? _languageArg
            : !string.IsNullOrWhiteSpace(settings.Language)
                ? settings.Language
                : LocalizationManager.DetectSystemLanguage();

        var normalized = LocalizationManager.NormalizeLanguageCode(language);
        LocalizationManager.Instance.Initialize(normalized);

        if (!string.Equals(settings.Language, normalized, StringComparison.OrdinalIgnoreCase))
        {
            settings.Language = normalized;
            settingsService.Save(settings);
        }
    }

    /// <summary>Головная проверка мониторинга датчиков: собирает реальные показания и пишет журнал.</summary>
    private void RunSelfTestMonitoring()
    {
        var exitCode = 0;
        try
        {
            using var monitor = new LibreHardwareMonitorService();
            monitor.Start();
            Thread.Sleep(4000); // дать датчикам обновиться
            var snapshot = monitor.GetSnapshot();

            var sb = new StringBuilder();
            sb.AppendLine($"snapshot_count={snapshot.Count}");
            foreach (var group in snapshot.GroupBy(x => x.HardwareName))
            {
                sb.AppendLine($"== {group.Key} ==");
                foreach (var s in group)
                    sb.AppendLine($"  {s.SensorName} [{s.SensorType}] = {s.Value:F1}");
            }
            File.WriteAllText(
                Path.Combine(AppContext.BaseDirectory, "monitoring-self-test.log"),
                sb.ToString());
        }
        catch (Exception ex)
        {
            exitCode = 1;
            File.WriteAllText(
                Path.Combine(AppContext.BaseDirectory, "monitoring-self-test.log"),
                "FAIL" + Environment.NewLine + ex);
        }
        Shutdown(exitCode);
    }

    /// <summary>Головной прогон сканирования без интерфейса: пишет отчёт и завершается с кодом 0/1.</summary>
    private void RunSelfTest(IServiceProvider sp)
    {
        var exitCode = 0;
        try
        {
            var scan = sp.GetRequiredService<IScanService>();
            var report = sp.GetRequiredService<IReportService>();
            var result = scan.ScanAsync(null, CancellationToken.None).GetAwaiter().GetResult();
            var markdown = report.BuildMarkdown(result);
            var path = report.SaveAsync(markdown, "self-test-report.md").GetAwaiter().GetResult();
            File.WriteAllText(
                Path.Combine(AppContext.BaseDirectory, "self-test.log"),
                $"OK findings={result.Findings.Count} report={path}{Environment.NewLine}{markdown}");
        }
        catch (Exception ex)
        {
            exitCode = 1;
            File.WriteAllText(
                Path.Combine(AppContext.BaseDirectory, "self-test.log"),
                "FAIL" + Environment.NewLine + ex);
        }
        Shutdown(exitCode);
    }

    /// <summary>Головная проверка драйверов: инвентаризация и поиск обновлений Windows Update.</summary>
    private void RunSelfTestDrivers(IServiceProvider sp)
    {
        var exitCode = 0;
        try
        {
            var inventory = sp.GetRequiredService<IDeviceInventoryService>();
            var updateService = sp.GetRequiredService<IDriverUpdateService>();
            var devices = inventory.GetDevicesAsync().GetAwaiter().GetResult();
            var result = updateService.CheckWindowsUpdateAsync().GetAwaiter().GetResult();

            var sb = new StringBuilder();
            sb.AppendLine($"devices={devices.Count}");
            sb.AppendLine($"update_check_succeeded={result.Succeeded}");
            sb.AppendLine($"updates={result.Updates.Count}");
            if (!result.Succeeded)
                sb.AppendLine("error=" + result.Error);
            foreach (var update in result.Updates)
            {
                sb.AppendLine(
                    $"  - {update.Title} | {update.DriverClass} | {update.Manufacturer} | {update.Model} | " +
                    $"{update.DriverDate:yyyy-MM-dd} | {update.HardwareIdText}");
            }
            File.WriteAllText(
                Path.Combine(AppContext.BaseDirectory, "drivers-self-test.log"),
                sb.ToString());
            if (!result.Succeeded)
                exitCode = 1;
        }
        catch (Exception ex)
        {
            exitCode = 1;
            File.WriteAllText(
                Path.Combine(AppContext.BaseDirectory, "drivers-self-test.log"),
                "FAIL" + Environment.NewLine + ex);
        }
        Shutdown(exitCode);
    }

    /// <summary>Головная проверка каталога программ и доступности WinGet (без установки).</summary>
    private void RunSelfTestCatalog(IServiceProvider sp)
    {
        var logPath = Path.Combine(AppContext.BaseDirectory, "catalog-self-test.log");
        var exitCode = 0;
        try
        {
            var catalog = sp.GetRequiredService<ISoftwareCatalogService>();
            var install = sp.GetRequiredService<ISoftwareInstallService>();
            var snapshot = catalog.LoadAsync().GetAwaiter().GetResult();
            var winget = install.CheckWingetAsync().GetAwaiter().GetResult();

            var sb = new StringBuilder();
            sb.AppendLine($"version={snapshot.Version}");
            sb.AppendLine($"is_built_in={snapshot.IsBuiltIn}");
            sb.AppendLine($"is_from_cache={snapshot.IsFromCache}");
            sb.AppendLine($"items={snapshot.Items.Count}");
            sb.AppendLine($"winget_available={winget.Available}");
            sb.AppendLine($"winget_version={winget.Version}");
            if (!string.IsNullOrWhiteSpace(winget.Error))
                sb.AppendLine("winget_error=" + winget.Error);
            foreach (var item in snapshot.Items)
                sb.AppendLine($"  - {item.Id} | {item.PackageId} | {item.InstallMethod} | {item.Version}");

            File.WriteAllText(logPath, sb.ToString());
            if (snapshot.Items.Count == 0)
                exitCode = 1;
        }
        catch (Exception ex)
        {
            exitCode = 1;
            File.WriteAllText(logPath, "FAIL" + Environment.NewLine + ex);
        }
        Shutdown(exitCode);
    }

    private void RegisterGlobalExceptionHandlers()
    {
        AppDomain.CurrentDomain.UnhandledException += (_, args) =>
            LogFatal("AppDomain", args.ExceptionObject as Exception);

        DispatcherUnhandledException += (_, args) =>
        {
            LogFatal("Dispatcher", args.Exception);
            args.Handled = true;
        };

        TaskScheduler.UnobservedTaskException += (_, args) =>
        {
            LogFatal("Task", args.Exception);
            args.SetObserved();
        };
    }

    private static void LogFatal(string source, Exception? ex)
    {
        if (ex is null) return;
        try
        {
            var dir = Path.Combine(AppContext.BaseDirectory, "crash-logs");
            Directory.CreateDirectory(dir);
            var path = Path.Combine(dir, $"{source}-{DateTime.Now:yyyyMMdd-HHmmss}.log");
            File.WriteAllText(path, ex.ToString());
        }
        catch
        {
            // Логирование сбоев не должно ронять приложение.
        }
    }
}
