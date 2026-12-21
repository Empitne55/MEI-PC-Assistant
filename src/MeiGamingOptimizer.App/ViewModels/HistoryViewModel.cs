using System.Collections.ObjectModel;
using MeiGamingOptimizer.Core.Contracts;
using MeiGamingOptimizer.Core.Models;

namespace MeiGamingOptimizer.App.ViewModels;

public sealed class HistoryViewModel : ViewModelBase
{
    private readonly IAppDatabase _db;
    private readonly ITweakService _tweaks;
    private string _status = "";

    public ObservableCollection<HistoryRecord> History { get; } = new();
    public ObservableCollection<AppliedChange> Changes { get; } = new();

    public string Status { get => _status; private set => SetProperty(ref _status, value); }

    public AsyncRelayCommand RefreshCommand { get; }
    public AsyncRelayCommand RevertAllCommand { get; }

    public HistoryViewModel(IAppDatabase db, ITweakService tweaks)
    {
        _db = db;
        _tweaks = tweaks;
        RefreshCommand = new AsyncRelayCommand(LoadAsync);
        RevertAllCommand = new AsyncRelayCommand(RevertAllAsync);
        _ = LoadAsync();
    }

    private async Task LoadAsync()
    {
        try
        {
            var h = await _db.GetHistoryAsync();
            History.Clear();
            foreach (var r in h) History.Add(r);

            var c = await _db.GetAppliedChangesAsync();
            Changes.Clear();
            foreach (var ch in c) Changes.Add(ch);
        }
        catch (Exception ex)
        {
            Status = "Не удалось прочитать историю: " + ex.Message;
        }
    }

    private async Task RevertAllAsync()
    {
        const string prefix = "tweak:";
        var ids = Changes
            .Where(c => !c.Reverted && c.ChangeKey.StartsWith(prefix, StringComparison.Ordinal))
            .Select(c => c.ChangeKey[prefix.Length..])
            .Distinct()
            .ToList();
        if (ids.Count == 0)
        {
            Status = "Нет изменений для отката.";
            return;
        }
        var r = await _tweaks.RevertGroupAsync(ids);
        Status = r.Message ?? "";
        await LoadAsync();
    }
}
