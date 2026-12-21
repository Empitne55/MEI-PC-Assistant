using System.IO;
using System.Text;
using System.Windows;
using System.Windows.Threading;
using MeiGamingOptimizer.App.ViewModels;
using MeiGamingOptimizer.Core;
using MeiGamingOptimizer.Core.Contracts;
using MeiGamingOptimizer.Infrastructure;
using MeiGamingOptimizer.Infrastructure.Monitoring;
using Microsoft.Extensions.DependencyInjection;

namespace MeiGamingOptimizer.App;

public partial class App : Application
{
    public static IServiceProvider Services { get; private set; } = null!;

    private static bool _selfTest;
    private static bool _selfTestMonitoring;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        ParseArgs(e.Args);
        RegisterGlobalExceptionHandlers();

        if (_selfTest)
        {
            RunSelfTest();
            return;
        }

        if (_selfTestMonitoring)
        {
            RunSelfTestMonitoring();
            return;
        }

        Services = MeiServices.CreateServiceProvider();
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
            }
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
    private void RunSelfTest()
    {
        var exitCode = 0;
        try
        {
            var sp = MeiServices.CreateServiceProvider();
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
