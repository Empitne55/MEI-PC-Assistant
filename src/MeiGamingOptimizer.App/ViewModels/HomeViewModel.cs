using MeiGamingOptimizer.Core.Contracts;

namespace MeiGamingOptimizer.App.ViewModels;

public sealed class HomeViewModel : ViewModelBase
{
    private readonly DiagnosticsViewModel _diagnostics;
    private readonly IAppDatabase _db;
    private string _lastScan = "Сканирование ещё не выполнялось.";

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
                ? $"Последнее сканирование: {h[0].ScannedAt:g} · {h[0].HardwareSummary}"
                : "Сканирование ещё не выполнялось.";
        }
        catch
        {
            LastScan = "История недоступна.";
        }
    }
}
