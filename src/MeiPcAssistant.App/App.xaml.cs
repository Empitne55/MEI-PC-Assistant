using System.IO;
using System.Text;
using System.ComponentModel;
using System.Diagnostics;
using System.Security.Principal;
using System.Windows;
using System.Windows.Threading;
using Microsoft.Win32;
using MeiPcAssistant.App.Views;
using MeiPcAssistant.App.ViewModels;
using MeiPcAssistant.App.Themes;
using MeiPcAssistant.Core;
using MeiPcAssistant.Core.Contracts;
using MeiPcAssistant.Core.Enums;
using MeiPcAssistant.Core.Localization;
using MeiPcAssistant.Core.Models;
using MeiPcAssistant.Core.Updates;
using MeiPcAssistant.Infrastructure;
using MeiPcAssistant.Infrastructure.Monitoring;
using MeiPcAssistant.Infrastructure.Windows;
using Microsoft.Extensions.DependencyInjection;

namespace MeiPcAssistant.App;

public partial class App : Application
{
    public static IServiceProvider Services { get; private set; } = null!;

    private static bool _selfTest;
    private static bool _selfTestMonitoring;
    private static bool _selfTestDrivers;
    private static bool _selfTestCatalog;
    private static bool _selfTestUpdate;
    private static bool _selfTestOffline;
    private static bool _selfTestOfflineInstall;
    private static bool _backgroundCheck;
    private static bool _trayMode;
    private static bool _openDrivers;
    private static bool _skipElevationPrompt;
    private static string? _languageArg;

    private TrayIconService? _tray;
    private MainWindow? _mainWindow;
    private MainViewModel? _mainViewModel;
    private ISettingsService? _settingsService;
    private bool _exiting;
    private bool _trayHintShown;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        ParseArgs(e.Args);
        RegisterGlobalExceptionHandlers();
        Services = MeiServices.CreateServiceProvider();
        InitializeLocalization(Services);
        VerifyPendingUpdate(Services);

        if (!IsElevated()
            && !_selfTest
            && !_selfTestMonitoring
            && !_selfTestDrivers
            && !_selfTestCatalog
            && !_selfTestUpdate
            && !_selfTestOffline
            && !_backgroundCheck
            && !_skipElevationPrompt
            && !TryRestartElevated(e.Args))
        {
            return;
        }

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

        if (_selfTestUpdate)
        {
            RunSelfTestUpdate(Services);
            return;
        }

        if (_selfTestOffline)
        {
            RunSelfTestOffline(Services);
            return;
        }

        if (_backgroundCheck)
        {
            RunBackgroundCheck(Services);
            return;
        }

        var settingsService = Services.GetRequiredService<ISettingsService>();
        var settings = settingsService.Load();
        ThemeManager.Apply(settings.Theme);
        var window = new MainWindow(Services);
        var viewModel = new MainViewModel(Services);
        window.DataContext = viewModel;
        MainWindow = window;
        _mainWindow = window;
        _mainViewModel = viewModel;
        _settingsService = settingsService;
        _tray = CreateTray(viewModel);
        _tray.SetPaused(settings.PauseMonitoring);
        window.Closing += OnMainWindowClosing;
        window.Show();
        if (_trayMode) window.Hide();
        if (_openDrivers) viewModel.OpenDrivers();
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
                case "--self-test-update":
                    _selfTestUpdate = true;
                    break;
                case "--self-test-offline":
                    _selfTestOffline = true;
                    break;
                case "--self-test-offline-install":
                    _selfTestOffline = true;
                    _selfTestOfflineInstall = true;
                    break;
                case "--background-check":
                    _backgroundCheck = true;
                    break;
                case "--tray":
                    _trayMode = true;
                    break;
                case "--open-drivers":
                    _openDrivers = true;
                    break;
                case "--skip-elevation-prompt":
                    _skipElevationPrompt = true;
                    break;
                case "--lang" when i + 1 < args.Length:
                    _languageArg = args[++i];
                    break;
            }
        }
    }

    private static bool IsElevated()
    {
        try
        {
            using var identity = WindowsIdentity.GetCurrent();
            return new WindowsPrincipal(identity).IsInRole(WindowsBuiltInRole.Administrator);
        }
        catch
        {
            return false;
        }
    }

    /// <summary>
    /// Приложение должно работать с правами администратора для установки драйверов.
    /// Показываем понятное объяснение до системного UAC и перезапускаем процесс с повышением.
    /// Текущий процесс всегда завершается; вызывающий код продолжает работу только в повышенном процессе.
    /// </summary>
    private static bool TryRestartElevated(string[] args)
    {
        var L = LocalizationManager.Instance;
        var answer = MessageBox.Show(
            L.Get("Elevation_Message"),
            L.Get("Elevation_Title"),
            MessageBoxButton.YesNo,
            MessageBoxImage.Question,
            MessageBoxResult.Yes);
        if (answer != MessageBoxResult.Yes)
        {
            MessageBox.Show(
                L.Get("Elevation_Declined"),
                L.Get("Elevation_Title"),
                MessageBoxButton.OK,
                MessageBoxImage.Information);
            if (Current is App app) app.Shutdown(0);
            return false;
        }

        try
        {
            var exe = Environment.ProcessPath;
            if (string.IsNullOrWhiteSpace(exe))
                throw new InvalidOperationException("Executable path is unavailable.");

            var psi = new ProcessStartInfo(exe)
            {
                UseShellExecute = true,
                Verb = "runas",
                WorkingDirectory = AppContext.BaseDirectory
            };
            foreach (var arg in args)
                psi.ArgumentList.Add(arg);
            Process.Start(psi);
            if (Current is App current) current.Shutdown(0);
            return false;
        }
        catch (Exception ex)
        {
            var canceled = ex is Win32Exception { NativeErrorCode: 1223 };
            var message = canceled
                ? L.Get("Elevation_Declined")
                : L.Format("Elevation_ErrorFormat", ex.Message);
            MessageBox.Show(message, L.Get("Elevation_Title"), MessageBoxButton.OK, MessageBoxImage.Warning);
            if (Current is App app) app.Shutdown(1);
            return false;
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
                : ReadInstallerLanguage() ?? LocalizationManager.DetectSystemLanguage();

        var normalized = LocalizationManager.NormalizeLanguageCode(language);
        LocalizationManager.Instance.Initialize(normalized);
        SyncInstallerLanguage(normalized);

        if (!string.Equals(settings.Language, normalized, StringComparison.OrdinalIgnoreCase))
        {
            settings.Language = normalized;
            settingsService.Save(settings);
        }
    }

    private const string InnoUninstallKey =
        @"Software\Microsoft\Windows\CurrentVersion\Uninstall\{E3C0A6D9-7B28-4F13-9E53-9C4A1B2D6E70}_is1";

    /// <summary>
    /// Синхронизирует язык приложения с установщиком, чтобы при обновлении
    /// диалог выбора языка установщика по умолчанию совпадал с выбором пользователя.
    /// </summary>
    public static void SyncInstallerLanguage(string languageCode)
    {
        try
        {
            var code = LocalizationManager.NormalizeLanguageCode(languageCode);
            using (var key = Registry.CurrentUser.CreateSubKey(@"Software\MeiPcAssistant"))
            {
                key?.SetValue("InstallerLanguage", code, RegistryValueKind.String);
            }

            using var uninstall = Registry.CurrentUser.OpenSubKey(InnoUninstallKey, writable: true);
            uninstall?.SetValue(
                "Inno Setup: Language",
                code == LocalizationManager.Russian ? "russian" : "english",
                RegistryValueKind.String);
        }
        catch
        {
            // Реестр недоступен (например, в ограниченной среде) — не блокируем запуск.
        }
    }

    /// <summary>Язык, выбранный в установщике Inno Setup (используется только до первого сохранения настроек).</summary>
    private static string? ReadInstallerLanguage()
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(@"Software\MeiPcAssistant");
            return key?.GetValue("InstallerLanguage") as string;
        }
        catch
        {
            return null;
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

    /// <summary>
    /// Головная проверка автономного каталога драйверов. С флагом
    /// --self-test-offline-install устанавливает все найденные подходящие пакеты
    /// и проверяет состояние устройств повторным сканированием.
    /// </summary>
    private void RunSelfTestOffline(IServiceProvider sp)
    {
        var logPath = Path.Combine(AppContext.BaseDirectory, "offline-self-test.log");
        var exitCode = 0;
        try
        {
            var offline = sp.GetRequiredService<IOfflineDriverService>();
            var status = offline.GetStatusAsync().GetAwaiter().GetResult();
            var sb = new StringBuilder();
            sb.AppendLine($"available={status.IsAvailable}");
            sb.AppendLine($"packages={status.PackageCount}");
            sb.AppendLine($"total_bytes={status.TotalBytes}");
            sb.AppendLine($"excluded={status.ExclusionCount}");
            if (!string.IsNullOrWhiteSpace(status.Error))
                sb.AppendLine("error=" + status.Error);
            var matches = offline.ScanAsync().GetAwaiter().GetResult();
            sb.AppendLine($"matches={matches.Count}");
            foreach (var match in matches)
            {
                sb.AppendLine(
                    $"  - {match.Device.Name} | {match.Device.InstanceId} | state={match.State} | " +
                    $"installable={match.IsInstallable} | package={match.Package?.Id ?? "-"} | " +
                    $"hwid={match.MatchingHardwareId}");
            }
            if (!status.IsAvailable)
                exitCode = 1;
            if (_selfTestOfflineInstall)
            {
                var installable = matches.Where(m => m.IsInstallable).ToList();
                sb.AppendLine($"installable={installable.Count}");
                var successes = 0;
                var failures = 0;
                foreach (var match in installable)
                {
                    var result = offline.InstallAsync(match, null, CancellationToken.None).GetAwaiter().GetResult();
                    if (result.Succeeded) successes++;
                    else failures++;
                    sb.AppendLine(
                        $"  install {match.Device.Name} [{match.Device.InstanceId}]: " +
                        $"success={result.Succeeded} reboot={result.RebootRequired} " +
                        $"error={result.Error ?? ""}");
                }
                var after = offline.ScanAsync().GetAwaiter().GetResult();
                sb.AppendLine($"after_matches={after.Count}");
                sb.AppendLine($"after_installable={after.Count(m => m.IsInstallable)}");
                foreach (var match in after)
                {
                    sb.AppendLine(
                        $"  after: {match.Device.Name} | {match.Device.InstanceId} | state={match.State} | " +
                        $"version={match.Device.DriverVersion} | installable={match.IsInstallable}");
                }
                if (installable.Count == 0 || failures > 0 || successes == 0)
                    exitCode = 1;
            }
            File.WriteAllText(logPath, sb.ToString());
        }
        catch (Exception ex)
        {
            exitCode = 1;
            File.WriteAllText(logPath, "FAIL" + Environment.NewLine + ex);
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

    /// <summary>Головная проверка обновления приложения через GitHub Releases (без скачивания/установки).</summary>
    private void RunSelfTestUpdate(IServiceProvider sp)
    {
        var logPath = Path.Combine(AppContext.BaseDirectory, "update-self-test.log");
        var exitCode = 0;
        try
        {
            var service = sp.GetRequiredService<IAppUpdateService>();
            var current = typeof(App).Assembly.GetName().Version?.ToString(3) ?? "0.1.0";
            var result = service.CheckAsync(current).GetAwaiter().GetResult();
            var exe = Environment.ProcessPath ?? "";
            var (signature, signer) = string.IsNullOrWhiteSpace(exe)
                ? (UpdateSignatureStatus.Error, (string?)null)
                : AuthenticodeVerifier.Verify(exe);

            var sb = new StringBuilder();
            sb.AppendLine($"current_version={current}");
            sb.AppendLine($"succeeded={result.Succeeded}");
            sb.AppendLine($"error={result.Error}");
            sb.AppendLine($"no_release_published={result.NoReleasePublished}");
            sb.AppendLine($"latest_version={result.LatestVersion}");
            sb.AppendLine($"update_available={result.IsUpdateAvailable}");
            sb.AppendLine($"release_page={result.ReleasePageUrl}");
            sb.AppendLine($"installer_name={result.InstallerName}");
            sb.AppendLine($"installer_size={result.InstallerSizeBytes}");
            sb.AppendLine($"has_checksum={!string.IsNullOrWhiteSpace(result.ExpectedSha256)}");
            sb.AppendLine($"self_signature={signature}");
            sb.AppendLine($"self_signer={signer}");
            sb.AppendLine();
            sb.AppendLine("release_notes:");
            sb.AppendLine(result.ReleaseNotes);
            File.WriteAllText(logPath, sb.ToString());
            if (!result.Succeeded) exitCode = 1;
        }
        catch (Exception ex)
        {
            exitCode = 1;
            File.WriteAllText(logPath, "FAIL" + Environment.NewLine + ex);
        }
        Shutdown(exitCode);
    }

    /// <summary>Подтверждаем результат предыдущего обновления только после реальной смены версии.</summary>
    private static void VerifyPendingUpdate(IServiceProvider services)
    {
        var settingsService = services.GetRequiredService<ISettingsService>();
        var settings = settingsService.Load();
        if (string.IsNullOrWhiteSpace(settings.PendingUpdateVersion)) return;

        var current = typeof(App).Assembly.GetName().Version?.ToString(3) ?? "0.1.0";
        var installed = string.Equals(
            GitHubReleaseParser.NormalizeVersion(current),
            GitHubReleaseParser.NormalizeVersion(settings.PendingUpdateVersion),
            StringComparison.OrdinalIgnoreCase);

        settings.LastUpdateResult = installed ? "installed" : "failed";
        settings.LastUpdateVersion = settings.PendingUpdateVersion;
        settings.PendingUpdateVersion = "";
        settings.PendingUpdateInstallerPath = "";
        settings.PendingUpdateStartedUnix = 0;
        settingsService.Save(settings);
    }

    public static void ShutdownForUpdate()
    {
        if (Current is not App app) return;
        app._exiting = true;
        app._tray?.Dispose();
        app._tray = null;
        app.Shutdown(0);
    }

    /// <summary>Фоновая проверка обновлений драйверов. При находках показывает окно-уведомление.</summary>
    private void RunBackgroundCheck(IServiceProvider sp)
    {
        var exitCode = 0;
        try
        {
            var service = sp.GetRequiredService<IBackgroundCheckService>();
            var result = service.RunAsync().GetAwaiter().GetResult();
            if (result.Executed && result.Succeeded && result.NewUpdates.Count > 0)
            {
                var notification = new NotificationWindow(result, service);
                notification.ShowDialog();
            }
            else if (result.Executed && !result.Succeeded)
            {
                exitCode = 1;
            }
        }
        catch (Exception ex)
        {
            LogFatal("Background", ex);
            exitCode = 1;
        }
        Shutdown(exitCode);
    }

    private TrayIconService CreateTray(MainViewModel viewModel)
    {
        return new TrayIconService(
            open: ShowMainWindow,
            checkDrivers: () =>
            {
                ShowMainWindow();
                viewModel.OpenDrivers(checkNow: true);
            },
            recentUpdates: ShowRecentUpdates,
            settings: () =>
            {
                ShowMainWindow();
                viewModel.OpenSettings();
            },
            pause: () => TogglePause(true),
            resume: () => TogglePause(false),
            exit: ExitApplication);
    }

    private void ShowMainWindow()
    {
        if (_mainWindow is null) return;
        if (_mainWindow.WindowState == WindowState.Minimized)
            _mainWindow.WindowState = WindowState.Normal;
        _mainWindow.Show();
        _mainWindow.Activate();
    }

    private void TogglePause(bool paused)
    {
        if (_settingsService is null) return;
        var settings = _settingsService.Load();
        if (settings.PauseMonitoring == paused) return;

        settings.PauseMonitoring = paused;
        _settingsService.Save(settings);
        _tray?.SetPaused(paused);

        var scheduler = Services.GetRequiredService<ISchedulerService>();
        var startup = Services.GetRequiredService<IStartupRegistrationService>();
        _ = Task.Run(async () =>
        {
            try
            {
                await scheduler.ApplyAsync(settings);
                startup.Apply(settings);
            }
            catch (Exception ex)
            {
                LogFatal("TrayPause", ex);
            }
        });

        var L = LocalizationManager.Instance;
        _tray?.ShowBalloon(
            L.Get("Tray_Title"),
            L.Get(paused ? "Tray_PausedText" : "Tray_ResumedText"));
    }

    private void ShowRecentUpdates()
    {
        ShowMainWindow();
        var L = LocalizationManager.Instance;
        var settings = _settingsService?.Load();
        if (settings is null || settings.LastCheckUnix <= 0)
        {
            MessageBox.Show(L.Get("Recent_NoData"), L.Get("Recent_Title"),
                MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        var date = DateTimeOffset.FromUnixTimeSeconds(settings.LastCheckUnix).LocalDateTime;
        var status = settings.LastCheckResult == "ok"
            ? L.Get("Recent_StatusOk")
            : L.Get("Recent_StatusFailed");
        var text = L.Format("Recent_BodyFull", date, settings.LastCheckUpdateCount, status);
        if (!string.IsNullOrWhiteSpace(settings.LastCheckError))
            text += Environment.NewLine + settings.LastCheckError;
        MessageBox.Show(text, L.Get("Recent_Title"),
            MessageBoxButton.OK, MessageBoxImage.Information);
    }

    private void ExitApplication()
    {
        _exiting = true;
        _tray?.Dispose();
        _tray = null;
        Shutdown(0);
    }

    private void OnMainWindowClosing(object? sender, CancelEventArgs e)
    {
        if (_exiting) return;

        if (_settingsService?.Load().CloseToTray == true)
        {
            e.Cancel = true;
            _mainWindow?.Hide();
            if (!_trayHintShown)
            {
                _trayHintShown = true;
                var L = LocalizationManager.Instance;
                _tray?.ShowBalloon(L.Get("Tray_Title"), L.Get("Tray_MinimizedText"));
            }
            return;
        }

        _exiting = true;
        _tray?.Dispose();
        _tray = null;
        Dispatcher.BeginInvoke(new Action(() => Shutdown(0)));
    }

    /// <summary>Запуск основного окна из фонового процесса (например, из уведомления).</summary>
    public static void LaunchMainWindow(string extraArgument)
    {
        try
        {
            var exe = Environment.ProcessPath;
            if (string.IsNullOrWhiteSpace(exe)) return;
            var psi = new ProcessStartInfo(exe)
            {
                UseShellExecute = false,
                WorkingDirectory = AppContext.BaseDirectory
            };
            psi.ArgumentList.Add(extraArgument);
            psi.ArgumentList.Add("--lang");
            psi.ArgumentList.Add(LocalizationManager.Instance.CurrentLanguage);
            psi.ArgumentList.Add("--data-dir");
            psi.ArgumentList.Add(AppPaths.DataDirectory);
            psi.ArgumentList.Add("--reports-dir");
            psi.ArgumentList.Add(AppPaths.ReportsDirectory);
            Process.Start(psi);
        }
        catch (Exception ex)
        {
            LogFatal("LaunchMainWindow", ex);
        }
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _tray?.Dispose();
        _tray = null;
        base.OnExit(e);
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
