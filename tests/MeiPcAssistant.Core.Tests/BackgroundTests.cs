using MeiPcAssistant.Core.Contracts;
using MeiPcAssistant.Core.Models;
using MeiPcAssistant.Core.Scheduling;
using MeiPcAssistant.Infrastructure.Background;
using Serilog;
using Xunit;

namespace MeiPcAssistant.Core.Tests;

public class SchedulerCommandBuilderTests
{
    private static AppSettings Settings(string mode, string start = "12:00", string end = "12:00") => new()
    {
        AutoMonitoringEnabled = true,
        ScheduleMode = mode,
        ScheduleStartTime = start,
        ScheduleEndTime = end
    };

    [Fact]
    public void Daily_schedule_with_window_builds_expected_arguments()
    {
        var settings = Settings("daily", "09:00", "13:00");
        var args = SchedulerCommandBuilder.BuildCreateArguments(settings, @"C:\App\Mei.exe", "TaskX");

        Assert.Contains("/Create", args);
        Assert.Contains("TaskX", args);
        Assert.Contains("/SC", args);
        Assert.Contains("DAILY", args);
        Assert.Contains("09:00", args);
        Assert.Contains("/RI", args);
        Assert.Contains("60", args);
        Assert.Contains("/DU", args);
        Assert.Contains("04:00", args);
    }

    [Fact]
    public void Daily_schedule_without_window_does_not_add_repetition()
    {
        var args = SchedulerCommandBuilder.BuildCreateArguments(Settings("daily", "10:00", "10:00"), @"C:\App\Mei.exe");

        Assert.Contains("DAILY", args);
        Assert.DoesNotContain("/RI", args);
        Assert.DoesNotContain("/DU", args);
    }

    [Fact]
    public void Custom_schedule_maps_days_in_week_order()
    {
        var settings = Settings("custom", "08:30", "09:30");
        settings.ScheduleDays = new List<string> { "Sun", "Mon", "wed", "bogus" };
        var args = SchedulerCommandBuilder.BuildCreateArguments(settings, @"C:\App\Mei.exe");
        var dayIndex = args.ToList().IndexOf("/D");

        Assert.True(dayIndex >= 0);
        Assert.Equal("MON,WED,SUN", args[dayIndex + 1]);
        Assert.Contains("08:30", args);
        Assert.Contains("01:00", args);
    }

    [Fact]
    public void Custom_schedule_without_days_throws()
    {
        var settings = Settings("custom");
        settings.ScheduleDays = new List<string>();

        Assert.Throws<ArgumentException>(() =>
            SchedulerCommandBuilder.BuildCreateArguments(settings, @"C:\App\Mei.exe"));
    }

    [Fact]
    public void Hourly_schedule_uses_hour_interval()
    {
        var args = SchedulerCommandBuilder.BuildCreateArguments(Settings("3h", "07:15"), @"C:\App\Mei.exe");
        var scIndex = args.ToList().IndexOf("/SC");
        var moIndex = args.ToList().IndexOf("/MO");

        Assert.Equal("HOURLY", args[scIndex + 1]);
        Assert.Equal("3", args[moIndex + 1]);
        Assert.Contains("07:15", args);
    }

    [Fact]
    public void Schedule_validation_and_normalization()
    {
        Assert.False(SchedulerCommandBuilder.IsValidTime("9:00"));
        Assert.False(SchedulerCommandBuilder.IsValidTime("25:00"));
        Assert.True(SchedulerCommandBuilder.IsValidTime("23:59"));
        Assert.Equal("off", SchedulerCommandBuilder.NormalizeMode("unknown"));
        Assert.Equal("6h", SchedulerCommandBuilder.NormalizeMode(" 6H "));
        Assert.Equal(new[] { "Mon", "Fri" },
            SchedulerCommandBuilder.NormalizeDays(new[] { "Fri", "mon", "mon", "bad" }));
    }

    [Fact]
    public void Should_register_only_when_enabled_unpaused_and_scheduled()
    {
        var settings = Settings("daily");
        Assert.True(SchedulerCommandBuilder.ShouldRegister(settings));
        settings.PauseMonitoring = true;
        Assert.False(SchedulerCommandBuilder.ShouldRegister(settings));
        settings.PauseMonitoring = false;
        settings.AutoMonitoringEnabled = false;
        Assert.False(SchedulerCommandBuilder.ShouldRegister(settings));
        settings.AutoMonitoringEnabled = true;
        settings.ScheduleMode = "off";
        Assert.False(SchedulerCommandBuilder.ShouldRegister(settings));
    }

    [Fact]
    public void Schedule_off_or_invalid_time_throws_when_building()
    {
        Assert.Throws<InvalidOperationException>(() =>
            SchedulerCommandBuilder.BuildCreateArguments(Settings("off"), @"C:\App\Mei.exe"));
        Assert.Throws<ArgumentException>(() =>
            SchedulerCommandBuilder.BuildCreateArguments(Settings("daily", "bad"), @"C:\App\Mei.exe"));
    }
}

public class BackgroundCheckServiceTests
{
    private sealed class FakeSettingsService : ISettingsService
    {
        public AppSettings Settings { get; set; } = new();
        public AppSettings Load() => Settings;
        public void Save(AppSettings settings) => Settings = settings;
    }

    private sealed class FakeDriverUpdates : IDriverUpdateService
    {
        public DriverUpdateScanResult Result { get; } = new() { Succeeded = true };
        public int Calls { get; private set; }
        public Task<DriverUpdateScanResult> CheckWindowsUpdateAsync(CancellationToken ct = default)
        {
            Calls++;
            return Task.FromResult(Result);
        }

        public Task<DriverInstallResult> InstallDriversAsync(
            IReadOnlyCollection<string> updateIds,
            CancellationToken ct = default)
            => Task.FromResult(new DriverInstallResult
            {
                Succeeded = false,
                Error = "Driver installation is not expected in background checks."
            });
    }

    private static DriverUpdateInfo Update(string id, string title = "") => new()
    {
        UpdateId = id,
        Title = string.IsNullOrEmpty(title) ? id : title
    };

    private static (BackgroundCheckService Service, FakeSettingsService Settings, FakeDriverUpdates Updates) Create(
        AppSettings? settings = null,
        Func<DateTimeOffset>? now = null)
    {
        var settingsService = new FakeSettingsService
        {
            Settings = settings ?? new AppSettings { AutoMonitoringEnabled = true }
        };
        var updates = new FakeDriverUpdates();
        var logger = new LoggerConfiguration().CreateLogger();
        var service = new BackgroundCheckService(
            settingsService,
            updates,
            logger,
            now ?? (() => DateTimeOffset.FromUnixTimeSeconds(1_000_000)));
        return (service, settingsService, updates);
    }

    [Fact]
    public async Task Disabled_or_paused_monitoring_is_skipped_without_checking()
    {
        var (service, settings, updates) = Create(new AppSettings { AutoMonitoringEnabled = false });
        var result = await service.RunAsync();
        Assert.False(result.Executed);
        Assert.Equal("disabled", result.SkipReason);
        Assert.Equal(0, updates.Calls);

        settings.Settings = new AppSettings { AutoMonitoringEnabled = true, PauseMonitoring = true };
        result = await service.RunAsync();
        Assert.False(result.Executed);
        Assert.Equal("paused", result.SkipReason);
        Assert.Equal(0, updates.Calls);
    }

    [Fact]
    public async Task Successful_check_filters_ignored_and_already_notified_updates()
    {
        var settings = new AppSettings
        {
            AutoMonitoringEnabled = true,
            NotifiedUpdateIds = new List<string> { "id2" },
            IgnoredUpdateIds = new List<string> { "id3" }
        };
        var (service, settingsService, updates) = Create(settings);
        updates.Result.Succeeded = true;
        updates.Result.Updates.Add(Update("id1", "Update 1"));
        updates.Result.Updates.Add(Update("id2", "Update 2"));
        updates.Result.Updates.Add(Update("id3", "Update 3"));

        var result = await service.RunAsync();

        Assert.True(result.Executed);
        Assert.True(result.Succeeded);
        Assert.Equal(3, result.UpdateCount);
        Assert.Single(result.NewUpdates);
        Assert.Equal("id1", result.NewUpdates[0].UpdateId);
        Assert.Equal(3, settingsService.Settings.LastCheckUpdateCount);
        Assert.Equal("ok", settingsService.Settings.LastCheckResult);
        Assert.Equal(1_000_000, settingsService.Settings.LastCheckUnix);
    }

    [Fact]
    public async Task Failed_check_records_error_and_returns_failure()
    {
        var (service, settingsService, updates) = Create();
        updates.Result.Succeeded = false;
        updates.Result.Error = "Windows Update unavailable";

        var result = await service.RunAsync();

        Assert.True(result.Executed);
        Assert.False(result.Succeeded);
        Assert.Equal("Windows Update unavailable", result.Error);
        Assert.Equal("failed", settingsService.Settings.LastCheckResult);
        Assert.Equal("Windows Update unavailable", settingsService.Settings.LastCheckError);
        Assert.Empty(result.NewUpdates);
    }

    [Fact]
    public async Task Mark_notified_then_next_run_returns_no_new_updates()
    {
        var (service, _, updates) = Create();
        updates.Result.Updates.Add(Update("id1"));

        service.MarkNotified(new[] { "id1" });
        var result = await service.RunAsync();

        Assert.Equal(1, result.UpdateCount);
        Assert.Empty(result.NewUpdates);
        Assert.Equal(1, updates.Calls);
    }

    [Fact]
    public async Task Ignore_removes_id_from_notified_and_hides_future_updates()
    {
        var (service, settings, updates) = Create();
        updates.Result.Updates.Add(Update("id1"));

        service.MarkNotified(new[] { "id1" });
        service.Ignore(new[] { "id1" });

        Assert.Contains("id1", settings.Settings.IgnoredUpdateIds);
        Assert.DoesNotContain("id1", settings.Settings.NotifiedUpdateIds);
        var result = await service.RunAsync();
        Assert.Empty(result.NewUpdates);
    }

    [Fact]
    public async Task Snooze_suppresses_notifications_until_deadline_and_clears_notified_flag()
    {
        var now = DateTimeOffset.FromUnixTimeSeconds(2_000_000);
        var (service, settings, updates) = Create(now: () => now);
        updates.Result.Updates.Add(Update("id1"));
        service.MarkNotified(new[] { "id1" });

        service.Snooze(new[] { "id1" }, TimeSpan.FromHours(1));
        Assert.DoesNotContain("id1", settings.Settings.NotifiedUpdateIds);
        Assert.Equal(now.AddHours(1).ToUnixTimeSeconds(), settings.Settings.SnoozeUntilUnix);

        var result = await service.RunAsync();
        Assert.Empty(result.NewUpdates);

        now = now.AddHours(2);
        result = await service.RunAsync();
        Assert.Single(result.NewUpdates);
    }

    [Fact]
    public async Task Update_id_falls_back_to_title_when_update_id_is_empty()
    {
        var (service, _, updates) = Create();
        updates.Result.Updates.Add(Update("", "Driver title"));
        service.MarkNotified(new[] { "Driver title" });

        var result = await service.RunAsync();
        Assert.Empty(result.NewUpdates);
    }
}
