using MeiPcAssistant.Core.Contracts;
using MeiPcAssistant.Core.Localization;

namespace MeiPcAssistant.App.ViewModels;

public sealed class HomeViewModel : ViewModelBase
{
    private readonly DiagnosticsViewModel _diagnostics;
    private readonly IAppDatabase _db;
    private string _lastScan = LocalizationManager.Instance.Get("Home_LastScan_None");

    public string LastScan
    {
        get => _lastScan;
        private set => SetProperty(ref _lastScan, value);
    }

    public Action? OpenDiagnostics { get; set; }

    public AsyncRelayCommand ScanCommand { get; }

    public HomeViewModel(DiagnosticsViewModel diagnostics, IAppDatabase db)
    {
        _diagnostics = diagnostics;
        _db = db;
        ScanCommand = new AsyncRelayCommand(async () =>
        {
            await _diagnostics.ScanAsync();
            OpenDiagnostics?.Invoke();
        });
        _ = LoadLastAsync();
    }

    private async Task LoadLastAsync()
    {
        try
        {
            var h = await _db.GetHistoryAsync(1);
            LastScan = h.Count > 0
                ? LocalizationManager.Instance.Format("Home_LastScan_Format", h[0].ScannedAt, h[0].HardwareSummary)
                : LocalizationManager.Instance.Get("Home_LastScan_None");
        }
        catch
        {
            LastScan = LocalizationManager.Instance.Get("Home_HistoryUnavailable");
        }
    }

    protected override void OnLanguageChanged()
    {
        _ = LoadLastAsync();
    }
}
