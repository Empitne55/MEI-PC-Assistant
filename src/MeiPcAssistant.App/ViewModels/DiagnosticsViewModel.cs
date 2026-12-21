using System.Collections.ObjectModel;
using MeiPcAssistant.Core.Contracts;
using MeiPcAssistant.Core.Diagnostics;
using MeiPcAssistant.Core.Localization;
using MeiPcAssistant.Core.Models;

namespace MeiPcAssistant.App.ViewModels;

public sealed class DiagnosticsViewModel : ViewModelBase
{
    private readonly IScanService _scan;
    private readonly IReportService _report;
    private readonly IAppDatabase _db;
    private readonly IRecommendationService _recommendations;

    private ScanResult? _result;
    private string _status = LocalizationManager.Instance.Get("Diag_Status_Initial");
    private int _progress;
    private bool _isScanning;
    private string _reportPath = "";
    private string _devicesSummary = "";

    public ScanResult? Result { get => _result; private set => SetProperty(ref _result, value); }
    public string Status { get => _status; private set => SetProperty(ref _status, value); }
    public int Progress { get => _progress; private set => SetProperty(ref _progress, value); }
    public bool IsScanning { get => _isScanning; private set => SetProperty(ref _isScanning, value); }
    public string ReportPath { get => _reportPath; private set => SetProperty(ref _reportPath, value); }
    public string DevicesSummary { get => _devicesSummary; private set => SetProperty(ref _devicesSummary, value); }

    public ObservableCollection<Finding> Findings { get; } = new();
    public ObservableCollection<AutostartEntry> Autostart { get; } = new();
    public ObservableCollection<TweakState> TweakStates { get; } = new();
    public ObservableCollection<DeviceItemViewModel> Devices { get; } = new();

    public string CpuName => Result?.Hardware.Cpu?.Name ?? "—";
    public string GpuName => Result?.Hardware.PrimaryGpu?.Name ?? "—";
    public string GpuDriver => Result?.Hardware.PrimaryGpu?.DriverVersion ?? "—";
    public string RamText => Result?.Hardware.Memory?.TotalBytes is > 0
        ? $"{Result.Hardware.Memory.TotalBytes / 1073741824.0:F1} {LocalizationManager.Instance.Get("Unit_GB")}"
        : "—";
    public string MotherboardText
    {
        get
        {
            var s = $"{Result?.Hardware.Motherboard?.Manufacturer} {Result?.Hardware.Motherboard?.Product}".Trim();
            return s.Length > 1 ? s : "—";
        }
    }
    public string WindowsText => Result is null
        ? "—"
        : LocalizationManager.Instance.Format(
            "Diag_WindowsFormat", Result.Windows.Caption, Result.Windows.Version, Result.Windows.BuildNumber);
    public string GameModeText => Bool(Result?.Windows.GameModeEnabled);
    public string HagsText => Bool(Result?.Windows.HagsEnabled);
    public string DefenderText => Bool(Result?.Windows.DefenderEnabled);
    public string TrimText => Bool(Result?.Windows.TrimEnabled);
    public string PowerPlanText => Result?.Windows.PowerPlanName ?? "—";

    private static string Bool(bool? v) => v switch
    {
        true => LocalizationManager.Instance.Get("Diag_Bool_Enabled"),
        false => LocalizationManager.Instance.Get("Diag_Bool_Disabled"),
        null => LocalizationManager.Instance.Get("Diag_Bool_Unknown")
    };

    public AsyncRelayCommand ScanCommand { get; }
    public AsyncRelayCommand ExportReportCommand { get; }

    public DiagnosticsViewModel(
        IScanService scan, IReportService report, IAppDatabase db, IRecommendationService recommendations)
    {
        _scan = scan;
        _report = report;
        _db = db;
        _recommendations = recommendations;
        ScanCommand = new AsyncRelayCommand(ScanAsync, () => !IsScanning);
        ExportReportCommand = new AsyncRelayCommand(ExportReportAsync, () => Result != null);
    }

    public async Task ScanAsync()
    {
        if (_isScanning) return;
        IsScanning = true;
        Progress = 0;
        try
        {
            var progress = new Progress<ScanProgress>(p =>
            {
                Status = p.Stage;
                Progress = p.Percent;
            });
            var result = await _scan.ScanAsync(progress);
            Result = result;
            RefreshDevices();
            NotifyDerived();

            Findings.Clear();
            foreach (var f in result.Findings) Findings.Add(f);
            Autostart.Clear();
            foreach (var a in result.Autostart) Autostart.Add(a);
            TweakStates.Clear();
            foreach (var t in result.TweakStates) TweakStates.Add(t);

            await _db.AddHistoryAsync(result);
            Status = LocalizationManager.Instance.Format("Diag_Status_ScanDone", result.Findings.Count);
            Progress = 100;
        }
        catch (Exception ex)
        {
            Status = LocalizationManager.Instance.Format("Diag_Status_ScanError", ex.Message);
        }
        finally
        {
            IsScanning = false;
            ScanCommand.RaiseCanExecuteChanged();
            ExportReportCommand.RaiseCanExecuteChanged();
        }
    }

    private void NotifyDerived()
    {
        OnPropertyChanged(nameof(CpuName));
        OnPropertyChanged(nameof(GpuName));
        OnPropertyChanged(nameof(GpuDriver));
        OnPropertyChanged(nameof(RamText));
        OnPropertyChanged(nameof(MotherboardText));
        OnPropertyChanged(nameof(WindowsText));
        OnPropertyChanged(nameof(GameModeText));
        OnPropertyChanged(nameof(HagsText));
        OnPropertyChanged(nameof(DefenderText));
        OnPropertyChanged(nameof(TrimText));
        OnPropertyChanged(nameof(PowerPlanText));
    }

    private void RefreshDevices()
    {
        Devices.Clear();
        var list = Result?.Hardware.Devices ?? new List<DeviceInfo>();
        foreach (var device in list
                     .OrderByDescending(d => d.ProblemCode != 0)
                     .ThenBy(d => d.Name, StringComparer.InvariantCultureIgnoreCase))
            Devices.Add(new DeviceItemViewModel(device));

        var problems = list.Count(d => d.ProblemCode != 0);
        DevicesSummary = list.Count == 0
            ? LocalizationManager.Instance.Get("Diag_DevicesEmpty")
            : LocalizationManager.Instance.Format("Diag_DevicesSummary", list.Count, problems);
    }

    private async Task ExportReportAsync()
    {
        if (Result == null) return;
        var md = _report.BuildMarkdown(Result);
        ReportPath = await _report.SaveAsync(md);
        Status = LocalizationManager.Instance.Format("Diag_Status_ReportSaved", ReportPath);
    }

    protected override void OnLanguageChanged()
    {
        if (Result != null)
        {
            Result.Findings.Clear();
            Result.Findings.AddRange(_recommendations.Analyze(Result));
            Result.Windows.PowerPlanName =
                LocalizationManager.GetPowerPlanName(Result.Windows.PowerPlanGuid);
            Findings.Clear();
            foreach (var f in Result.Findings) Findings.Add(f);
        }
        RefreshDevices();
        NotifyDerived();

        if (_isScanning) return;
        if (!string.IsNullOrEmpty(ReportPath))
            Status = LocalizationManager.Instance.Format("Diag_Status_ReportSaved", ReportPath);
        else if (Result != null)
            Status = LocalizationManager.Instance.Format("Diag_Status_ScanDone", Result.Findings.Count);
        else
            Status = LocalizationManager.Instance.Get("Diag_Status_Initial");
    }
}
