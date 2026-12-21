using System.Collections.ObjectModel;
using MeiPcAssistant.Core.Contracts;
using MeiPcAssistant.Core.Localization;
using MeiPcAssistant.Core.Models;

namespace MeiPcAssistant.App.ViewModels;

/// <summary>Отображаемая запись изменения с локализованным описанием текущего языка.</summary>
public sealed class HistoryChangeItem
{
    public HistoryChangeItem(AppliedChange source, string description)
    {
        Source = source;
        Description = description;
    }

    public AppliedChange Source { get; }
    public string ChangeKey => Source.ChangeKey;
    public string Description { get; }
    public string TargetKey => Source.TargetKey;
    public DateTime AppliedAt => Source.AppliedAt;
    public bool Reverted => Source.Reverted;
}

public sealed class HistoryViewModel : ViewModelBase
{
    private readonly IAppDatabase _db;
    private readonly ITweakService _tweaks;
    private string _status = "";

    public ObservableCollection<HistoryRecord> History { get; } = new();
    public ObservableCollection<HistoryChangeItem> Changes { get; } = new();

    public string Status { get => _status; private set => SetProperty(ref _status, value); }
    public bool HasChanges => Changes.Count > 0;
    public bool HasHistory => History.Count > 0;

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
            var catalog = _tweaks.GetCatalog().ToDictionary(t => t.Id, t => t.Title);
            Changes.Clear();
            const string prefix = "tweak:";
            foreach (var ch in c)
            {
                var description = ch.Description;
                if (ch.ChangeKey.StartsWith(prefix, StringComparison.Ordinal) &&
                    catalog.TryGetValue(ch.ChangeKey[prefix.Length..], out var title))
                {
                    description = title;
                }
                Changes.Add(new HistoryChangeItem(ch, description));
            }
            Status = "";
            OnPropertyChanged(nameof(HasChanges));
            OnPropertyChanged(nameof(HasHistory));
        }
        catch (Exception ex)
        {
            Status = LocalizationManager.Instance.Format("History_LoadError", ex.Message);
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
            Status = LocalizationManager.Instance.Get("History_NoChanges");
            return;
        }
        var r = await _tweaks.RevertGroupAsync(ids);
        Status = r.Message ?? "";
        await LoadAsync();
    }

    protected override void OnLanguageChanged()
    {
        _ = LoadAsync();
    }
}
