using System.Collections.ObjectModel;
using System.ComponentModel;
using MeiPcAssistant.Core.Contracts;
using MeiPcAssistant.Core.Enums;
using MeiPcAssistant.Core.Localization;
using MeiPcAssistant.Core.Models;

namespace MeiPcAssistant.App.ViewModels;

public sealed class HomeViewModel : ViewModelBase
{
    private readonly DiagnosticsViewModel _diagnostics;
    private readonly IAppDatabase _db;
    private HistoryRecord? _lastRecord;
    private string _lastScan = LocalizationManager.Instance.Get("Home_LastScan_None");
    private string _systemStatus = LocalizationManager.Instance.Get("Dash_Status_NeedsScan");
    private string _systemStatusDetail = LocalizationManager.Instance.Get("Home_LastScan_None");
    private string _profileText = "";
    private string _cpuValue = "—";
    private string _cpuDetail = "";
    private string _gpuValue = "—";
    private string _gpuDetail = "";
    private string _ramValue = "—";
    private string _ramDetail = "";
    private string _storageValue = "—";
    private string _storageDetail = "";
    private bool _hasScan;

    public HomeViewModel(DiagnosticsViewModel diagnostics, IAppDatabase db)
    {
        _diagnostics = diagnostics;
        _db = db;
        _diagnostics.PropertyChanged += OnDiagnosticsPropertyChanged;
        _diagnostics.Findings.CollectionChanged += (_, _) => RefreshRecommendations();

        OpenDiagnosticsCommand = new RelayCommand(() => OpenDiagnostics?.Invoke());
        OpenMonitoringCommand = new RelayCommand(() => OpenMonitoring?.Invoke());
        OpenDriversCommand = new RelayCommand(() => OpenDrivers?.Invoke());
        OpenOptimizationCommand = new RelayCommand(() => OpenOptimization?.Invoke());
        OpenHistoryCommand = new RelayCommand(() => OpenHistory?.Invoke());
        OpenSettingsCommand = new RelayCommand(() => OpenSettings?.Invoke());

        ScanCommand = new AsyncRelayCommand(async () =>
        {
            await _diagnostics.ScanAsync();
            await LoadAsync();
            OpenDiagnostics?.Invoke();
        });
        _ = LoadAsync();
    }

    public Action? OpenDiagnostics { get; set; }
    public Action? OpenMonitoring { get; set; }
    public Action? OpenDrivers { get; set; }
    public Action? OpenOptimization { get; set; }
    public Action? OpenHistory { get; set; }
    public Action? OpenSettings { get; set; }

    public ObservableCollection<AppliedChange> RecentChanges { get; } = new();
    public ObservableCollection<Finding> Recommendations { get; } = new();

    public string LastScan { get => _lastScan; private set => SetProperty(ref _lastScan, value); }
    public string SystemStatus { get => _systemStatus; private set => SetProperty(ref _systemStatus, value); }
    public string SystemStatusDetail { get => _systemStatusDetail; private set => SetProperty(ref _systemStatusDetail, value); }
    public string ProfileText { get => _profileText; private set => SetProperty(ref _profileText, value); }
    public string CpuValue { get => _cpuValue; private set => SetProperty(ref _cpuValue, value); }
    public string CpuDetail { get => _cpuDetail; private set => SetProperty(ref _cpuDetail, value); }
    public string GpuValue { get => _gpuValue; private set => SetProperty(ref _gpuValue, value); }
    public string GpuDetail { get => _gpuDetail; private set => SetProperty(ref _gpuDetail, value); }
    public string RamValue { get => _ramValue; private set => SetProperty(ref _ramValue, value); }
    public string RamDetail { get => _ramDetail; private set => SetProperty(ref _ramDetail, value); }
    public string StorageValue { get => _storageValue; private set => SetProperty(ref _storageValue, value); }
    public string StorageDetail { get => _storageDetail; private set => SetProperty(ref _storageDetail, value); }
    public bool HasScan { get => _hasScan; private set => SetProperty(ref _hasScan, value); }
    public bool HasRecentChanges => RecentChanges.Count > 0;
    public bool HasRecommendations => Recommendations.Count > 0;

    public string Greeting
    {
        get
        {
            var hour = DateTime.Now.Hour;
            var key = hour >= 5 && hour < 12 ? "Home_Greeting_Morning"
                : hour >= 12 && hour < 18 ? "Home_Greeting_Day"
                : hour >= 18 && hour < 23 ? "Home_Greeting_Evening"
                : "Home_Greeting_Night";
            return LocalizationManager.Instance.Get(key);
        }
    }

    public AsyncRelayCommand ScanCommand { get; }
    public RelayCommand OpenDiagnosticsCommand { get; }
    public RelayCommand OpenMonitoringCommand { get; }
    public RelayCommand OpenDriversCommand { get; }
    public RelayCommand OpenOptimizationCommand { get; }
    public RelayCommand OpenHistoryCommand { get; }
    public RelayCommand OpenSettingsCommand { get; }

    private void OnDiagnosticsPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(DiagnosticsViewModel.Result))
        {
            RefreshFromResult();
            RefreshRecommendations();
        }
    }

    private async Task LoadAsync()
    {
        try
        {
            var history = await _db.GetHistoryAsync(1);
            _lastRecord = history.FirstOrDefault();
        }
        catch
        {
            _lastRecord = null;
        }

        try
        {
            var changes = await _db.GetAppliedChangesAsync();
            RecentChanges.Clear();
            foreach (var change in changes.OrderByDescending(c => c.AppliedAt).Take(6))
                RecentChanges.Add(change);
        }
        catch
        {
            RecentChanges.Clear();
        }

        OnPropertyChanged(nameof(HasRecentChanges));
        RefreshTexts();
        RefreshFromResult();
    }

    private void RefreshTexts()
    {
        LastScan = _lastRecord is not null
            ? LocalizationManager.Instance.Format("Home_LastScan_Short", _lastRecord.ScannedAt)
            : LocalizationManager.Instance.Get("Home_LastScan_None");

        if (_diagnostics.Result is null)
        {
            SystemStatus = LocalizationManager.Instance.Get("Dash_Status_NeedsScan");
            SystemStatusDetail = LastScan;
            ProfileText = LocalizationManager.Instance.Format("Dash_ActiveProfile", "—");
        }
        else
        {
            var result = _diagnostics.Result;
            SystemStatus = result.Findings.Count == 0
                ? LocalizationManager.Instance.Get("Dash_Status_Ready")
                : LocalizationManager.Instance.Format("Dash_Status_Findings", result.Findings.Count, result.Findings.Count(f => f.Severity == Severity.Critical));
            SystemStatusDetail = LastScan;
            ProfileText = LocalizationManager.Instance.Format("Dash_ActiveProfile", _diagnostics.PowerPlanText);
        }

        OnPropertyChanged(nameof(Greeting));
        RefreshRecommendations();
    }

    private void RefreshFromResult()
    {
        var result = _diagnostics.Result;
        HasScan = result is not null;
        if (result is null)
        {
            CpuValue = "—";
            CpuDetail = LocalizationManager.Instance.Get("Dash_NoData");
            GpuValue = "—";
            GpuDetail = "";
            RamValue = "—";
            RamDetail = "";
            StorageValue = "—";
            StorageDetail = "";
            return;
        }

        var hardware = result.Hardware;
        if (hardware.Cpu is { } cpu)
        {
            CpuValue = ShortCpuName(cpu.Name);
            CpuDetail = LocalizationManager.Instance.Format("Dash_Cpu_Detail", cpu.Cores, cpu.LogicalProcessors);
        }
        else
        {
            CpuValue = "—";
            CpuDetail = LocalizationManager.Instance.Get("Dash_NoData");
        }

        var gpu = hardware.PrimaryGpu;
        if (gpu is not null)
        {
            GpuValue = ShortGpuName(gpu.Name);
            GpuDetail = string.IsNullOrWhiteSpace(gpu.DriverVersion)
                ? ""
                : LocalizationManager.Instance.Format("Dash_Gpu_Detail", gpu.DriverVersion);
        }
        else
        {
            GpuValue = "—";
            GpuDetail = LocalizationManager.Instance.Get("Dash_NoData");
        }

        if (hardware.Memory is { TotalBytes: > 0 } memory)
        {
            var gb = memory.TotalBytes / 1073741824.0;
            RamValue = string.Format(LocalizationManager.Instance.Culture, "{0:F1} {1}", gb, LocalizationManager.Instance.Get("Unit_GB"));
            var spec = string.IsNullOrWhiteSpace(memory.Type)
                ? $"{memory.ModuleCount}"
                : $"{memory.ModuleCount} × {memory.Type}";
            RamDetail = memory.SpeedMhz is > 0
                ? LocalizationManager.Instance.Format("Dash_Ram_Static", spec, memory.SpeedMhz)
                : spec;
        }
        else
        {
            RamValue = "—";
            RamDetail = LocalizationManager.Instance.Get("Dash_NoData");
        }

        if (hardware.Storage.Count > 0)
        {
            var total = hardware.Storage.Aggregate(0UL, (sum, s) => sum + s.SizeBytes);
            StorageValue = FormatBytes(total);
            StorageDetail = LocalizationManager.Instance.Format("Dash_Storage_Detail", hardware.Storage.Count);
        }
        else
        {
            StorageValue = "—";
            StorageDetail = LocalizationManager.Instance.Get("Dash_NoData");
        }
    }

    private static string FormatBytes(ulong bytes)
    {
        const double tb = 1099511627776.0;
        const double gb = 1073741824.0;
        if (bytes >= tb)
            return string.Format(LocalizationManager.Instance.Culture, "{0:F2} {1}", bytes / tb, LocalizationManager.Instance.Get("Unit_TB"));
        return string.Format(LocalizationManager.Instance.Culture, "{0:F1} {1}", bytes / gb, LocalizationManager.Instance.Get("Unit_GB"));
    }

    private static string ShortCpuName(string name)
    {
        if (string.IsNullOrWhiteSpace(name)) return "—";
        var cleaned = System.Text.RegularExpressions.Regex.Replace(name, @"\s+\d+-Core\s+Processor$", "", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
        cleaned = System.Text.RegularExpressions.Regex.Replace(cleaned, @"\s+Processor$", "", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
        return cleaned.Trim();
    }

    private static string ShortGpuName(string name)
    {
        if (string.IsNullOrWhiteSpace(name)) return "—";
        var cleaned = name.Trim();
        if (cleaned.StartsWith("NVIDIA ", StringComparison.OrdinalIgnoreCase))
            cleaned = cleaned["NVIDIA ".Length..];
        return cleaned;
    }

    private void RefreshRecommendations()
    {
        Recommendations.Clear();
        var findings = _diagnostics.Findings;
        foreach (var finding in findings
                     .OrderBy(f => f.Severity)
                     .Take(5))
            Recommendations.Add(finding);
        OnPropertyChanged(nameof(HasRecommendations));
        OnPropertyChanged(nameof(SystemStatus));
    }

    protected override void OnLanguageChanged()
    {
        RefreshTexts();
        _ = LoadAsync();
    }
}
