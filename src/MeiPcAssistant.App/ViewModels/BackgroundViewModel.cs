using System.Collections.ObjectModel;
using MeiPcAssistant.Core.Contracts;
using MeiPcAssistant.Core.Localization;
using MeiPcAssistant.Core.Models;
using MeiPcAssistant.Core.Scheduling;

namespace MeiPcAssistant.App.ViewModels;

public sealed class ScheduleModeOption : ViewModelBase
{
    public ScheduleModeOption(string code) => Code = code;

    public string Code { get; }
    public string DisplayKey => Code switch
    {
        "daily" => "Schedule_Mode_Daily",
        "1h" => "Schedule_Mode_1h",
        "3h" => "Schedule_Mode_3h",
        "6h" => "Schedule_Mode_6h",
        "12h" => "Schedule_Mode_12h",
        "custom" => "Schedule_Mode_Custom",
        _ => "Schedule_Mode_Off"
    };
    public string DisplayName => LocalizationManager.Instance.Get(DisplayKey);

    protected override void OnLanguageChanged() => OnPropertyChanged(nameof(DisplayName));
    public override string ToString() => DisplayName;
}

public sealed class BackgroundViewModel : ViewModelBase
{
    private readonly ISettingsService _settingsService;
    private readonly ISchedulerService _scheduler;
    private readonly IStartupRegistrationService _startup;
    private readonly AppSettings _settings;

    private bool _autoMonitoringEnabled;
    private bool _pauseMonitoring;
    private bool _runCheckOnLogon;
    private bool _autoStartWithWindows;
    private bool _closeToTray;
    private string _startTime = "12:00";
    private string _endTime = "12:00";
    private bool _monday, _tuesday, _wednesday, _thursday, _friday, _saturday, _sunday;
    private ScheduleModeOption _selectedMode;
    private bool _isApplying;
    private string _statusKey = "";
    private string? _statusArgument;

    public ObservableCollection<ScheduleModeOption> ScheduleModes { get; } = new();

    public bool AutoMonitoringEnabled
    {
        get => _autoMonitoringEnabled;
        set => SetProperty(ref _autoMonitoringEnabled, value);
    }

    public bool PauseMonitoring
    {
        get => _pauseMonitoring;
        set => SetProperty(ref _pauseMonitoring, value);
    }

    public bool RunCheckOnLogon
    {
        get => _runCheckOnLogon;
        set => SetProperty(ref _runCheckOnLogon, value);
    }

    public bool AutoStartWithWindows
    {
        get => _autoStartWithWindows;
        set => SetProperty(ref _autoStartWithWindows, value);
    }

    public bool CloseToTray
    {
        get => _closeToTray;
        set => SetProperty(ref _closeToTray, value);
    }

    public ScheduleModeOption SelectedScheduleMode
    {
        get => _selectedMode;
        set
        {
            if (!SetProperty(ref _selectedMode, value) || value is null) return;
            OnPropertyChanged(nameof(ShowWindow));
            OnPropertyChanged(nameof(ShowDays));
        }
    }

    public bool ShowWindow => SelectedScheduleMode.Code is "daily" or "custom";
    public bool ShowDays => SelectedScheduleMode.Code == "custom";

    public string StartTime
    {
        get => _startTime;
        set => SetProperty(ref _startTime, value);
    }

    public string EndTime
    {
        get => _endTime;
        set => SetProperty(ref _endTime, value);
    }

    public bool Monday { get => _monday; set => SetProperty(ref _monday, value); }
    public bool Tuesday { get => _tuesday; set => SetProperty(ref _tuesday, value); }
    public bool Wednesday { get => _wednesday; set => SetProperty(ref _wednesday, value); }
    public bool Thursday { get => _thursday; set => SetProperty(ref _thursday, value); }
    public bool Friday { get => _friday; set => SetProperty(ref _friday, value); }
    public bool Saturday { get => _saturday; set => SetProperty(ref _saturday, value); }
    public bool Sunday { get => _sunday; set => SetProperty(ref _sunday, value); }

    public bool IsApplying
    {
        get => _isApplying;
        private set => SetProperty(ref _isApplying, value);
    }

    public string Status => _statusKey == ""
        ? ""
        : _statusArgument is null
            ? LocalizationManager.Instance.Get(_statusKey)
            : LocalizationManager.Instance.Format(_statusKey, _statusArgument);

    public AsyncRelayCommand ApplyCommand { get; }

    public BackgroundViewModel(
        ISettingsService settingsService,
        ISchedulerService scheduler,
        IStartupRegistrationService startup)
    {
        _settingsService = settingsService;
        _scheduler = scheduler;
        _startup = startup;
        _settings = settingsService.Load();

        _autoMonitoringEnabled = _settings.AutoMonitoringEnabled;
        _pauseMonitoring = _settings.PauseMonitoring;
        _runCheckOnLogon = _settings.RunCheckOnLogon;
        _autoStartWithWindows = _settings.AutoStartWithWindows;
        _closeToTray = _settings.CloseToTray;
        _startTime = SchedulerCommandBuilder.IsValidTime(_settings.ScheduleStartTime)
            ? _settings.ScheduleStartTime
            : "12:00";
        _endTime = SchedulerCommandBuilder.IsValidTime(_settings.ScheduleEndTime)
            ? _settings.ScheduleEndTime
            : _startTime;

        var days = SchedulerCommandBuilder.NormalizeDays(_settings.ScheduleDays).ToHashSet(StringComparer.OrdinalIgnoreCase);
        _monday = days.Contains("Mon");
        _tuesday = days.Contains("Tue");
        _wednesday = days.Contains("Wed");
        _thursday = days.Contains("Thu");
        _friday = days.Contains("Fri");
        _saturday = days.Contains("Sat");
        _sunday = days.Contains("Sun");

        foreach (var code in new[] { "off", "daily", "1h", "3h", "6h", "12h", "custom" })
            ScheduleModes.Add(new ScheduleModeOption(code));

        var mode = SchedulerCommandBuilder.NormalizeMode(_settings.ScheduleMode);
        _selectedMode = ScheduleModes.First(m => m.Code == mode);
        ApplyCommand = new AsyncRelayCommand(ApplyAsync, () => !IsApplying);
    }

    public async Task ApplyAsync()
    {
        if (IsApplying) return;
        var L = LocalizationManager.Instance;

        if (!SchedulerCommandBuilder.IsValidTime(StartTime))
        {
            SetStatus("Schedule_ErrorTime");
            return;
        }
        if (ShowWindow && !SchedulerCommandBuilder.IsValidTime(EndTime))
        {
            SetStatus("Schedule_ErrorTime");
            return;
        }
        if (ShowDays && !GetSelectedDays().Any())
        {
            SetStatus("Schedule_ErrorDays");
            return;
        }

        IsApplying = true;
        SetStatus("Schedule_Applying");
        try
        {
            _settings.AutoMonitoringEnabled = AutoMonitoringEnabled;
            _settings.PauseMonitoring = PauseMonitoring;
            _settings.RunCheckOnLogon = RunCheckOnLogon;
            _settings.AutoStartWithWindows = AutoStartWithWindows;
            _settings.CloseToTray = CloseToTray;
            _settings.ScheduleMode = SelectedScheduleMode.Code;
            _settings.ScheduleStartTime = StartTime.Trim();
            _settings.ScheduleEndTime = EndTime.Trim();
            _settings.ScheduleDays = GetSelectedDays().ToList();
            _settingsService.Save(_settings);

            var schedulerResult = await _scheduler.ApplyAsync(_settings);
            var startupResult = _startup.Apply(_settings);
            if (!schedulerResult.Succeeded)
                SetStatus("Schedule_ErrorScheduler", schedulerResult.Error);
            else if (!startupResult.Succeeded)
                SetStatus("Schedule_ErrorStartup", startupResult.Error);
            else
                SetStatus("Schedule_Applied");
        }
        catch (Exception ex)
        {
            SetStatus("Schedule_ErrorScheduler", ex.Message);
        }
        finally
        {
            IsApplying = false;
            ApplyCommand.RaiseCanExecuteChanged();
        }
    }

    private IEnumerable<string> GetSelectedDays()
    {
        if (Monday) yield return "Mon";
        if (Tuesday) yield return "Tue";
        if (Wednesday) yield return "Wed";
        if (Thursday) yield return "Thu";
        if (Friday) yield return "Fri";
        if (Saturday) yield return "Sat";
        if (Sunday) yield return "Sun";
    }

    private void SetStatus(string key, string? argument = null)
    {
        _statusKey = key;
        _statusArgument = argument;
        OnPropertyChanged(nameof(Status));
    }

    protected override void OnLanguageChanged() => OnPropertyChanged(nameof(Status));
}
