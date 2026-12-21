using System.Collections.ObjectModel;
using MeiGamingOptimizer.Core.Contracts;
using MeiGamingOptimizer.Core.Diagnostics;
using MeiGamingOptimizer.Core.Models;

namespace MeiGamingOptimizer.App.ViewModels;

public sealed class DiagnosticsViewModel : ViewModelBase
{
    private readonly IScanService _scan;
    private readonly IReportService _report;
    private readonly IAppDatabase _db;

    private ScanResult? _result;
    private string _status = "Нажмите «Сканировать компьютер», чтобы начать.";
    private int _progress;
    private bool _isScanning;
    private string _reportPath = "";

    public ScanResult? Result { get => _result; private set => SetProperty(ref _result, value); }
    public string Status { get => _status; private set => SetProperty(ref _status, value); }
    public int Progress { get => _progress; private set => SetProperty(ref _progress, value); }
    public bool IsScanning { get => _isScanning; private set => SetProperty(ref _isScanning, value); }
    public string ReportPath { get => _reportPath; private set => SetProperty(ref _reportPath, value); }

    public ObservableCollection<Finding> Findings { get; } = new();
    public ObservableCollection<AutostartEntry> Autostart { get; } = new();
    public ObservableCollection<TweakState> TweakStates { get; } = new();

    public string CpuName => Result?.Hardware.Cpu?.Name ?? "—";
    public string GpuName => Result?.Hardware.PrimaryGpu?.Name ?? "—";
    public string GpuDriver => Result?.Hardware.PrimaryGpu?.DriverVersion ?? "—";
    public string RamText => Result?.Hardware.Memory?.TotalBytes is > 0
        ? $"{Result.Hardware.Memory.TotalBytes / 1073741824.0:F1} GB"
        : "—";
    public string MotherboardText
    {
        get
        {
            var s = $"{Result?.Hardware.Motherboard?.Manufacturer} {Result?.Hardware.Motherboard?.Product}".Trim();
            return s.Length > 1 ? s : "—";
        }
    }
    public string WindowsText => $"{Result?.Windows.Caption} {Result?.Windows.Version} (build {Result?.Windows.BuildNumber})";
    public string GameModeText => Bool(Result?.Windows.GameModeEnabled);
    public string HagsText => Bool(Result?.Windows.HagsEnabled);
    public string DefenderText => Bool(Result?.Windows.DefenderEnabled);
    public string TrimText => Bool(Result?.Windows.TrimEnabled);
    public string PowerPlanText => Result?.Windows.PowerPlanName ?? "—";

    private static string Bool(bool? v) => v switch
    {
        true => "Включено",
        false => "Выключено",
        null => "Не определено"
    };

    public AsyncRelayCommand ScanCommand { get; }
    public AsyncRelayCommand ExportReportCommand { get; }

    public DiagnosticsViewModel(IScanService scan, IReportService report, IAppDatabase db)
    {
        _scan = scan;
        _report = report;
        _db = db;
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
            NotifyDerived();

            Findings.Clear();
            foreach (var f in result.Findings) Findings.Add(f);
            Autostart.Clear();
            foreach (var a in result.Autostart) Autostart.Add(a);
            TweakStates.Clear();
            foreach (var t in result.TweakStates) TweakStates.Add(t);

            await _db.AddHistoryAsync(result);
            Status = $"Сканирование завершено: {result.Findings.Count} находок.";
            Progress = 100;
        }
        catch (Exception ex)
        {
            Status = "Ошибка сканирования: " + ex.Message;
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

    private async Task ExportReportAsync()
    {
        if (Result == null) return;
        var md = _report.BuildMarkdown(Result);
        ReportPath = await _report.SaveAsync(md);
        Status = "Отчёт сохранён: " + ReportPath;
    }
}
