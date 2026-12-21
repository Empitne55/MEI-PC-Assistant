using System.Collections.ObjectModel;
using MeiPcAssistant.Core.Contracts;
using MeiPcAssistant.Core.Enums;
using MeiPcAssistant.Core.Localization;
using MeiPcAssistant.Core.Models;

namespace MeiPcAssistant.App.ViewModels;

public sealed class OptimizationViewModel : ViewModelBase
{
    private readonly ITweakService _tweaks;
    private string _status = "";

    public ObservableCollection<TweakState> Tweaks { get; } = new();
    public ObservableCollection<OptimizationGroupViewModel> Groups { get; } = new();

    public string Status { get => _status; private set => SetProperty(ref _status, value); }

    public AsyncRelayCommand RefreshCommand { get; }
    public AsyncRelayCommand<TweakState> ApplyTweakCommand { get; }
    public AsyncRelayCommand<TweakState> RevertTweakCommand { get; }
    public AsyncRelayCommand ApplyAllSafeCommand { get; }
    public AsyncRelayCommand RevertAllCommand { get; }

    public OptimizationViewModel(ITweakService tweaks)
    {
        _tweaks = tweaks;

        RefreshCommand = new AsyncRelayCommand(LoadAsync);
        ApplyTweakCommand = new AsyncRelayCommand<TweakState>(async t =>
        {
            if (t == null) return;
            try
            {
                var r = await _tweaks.ApplyAsync(t.Definition.Id);
                Status = r.Message ?? "";
                await LoadAsync();
            }
            catch (Exception ex)
            {
                SetOperationError(ex);
            }
        });
        RevertTweakCommand = new AsyncRelayCommand<TweakState>(async t =>
        {
            if (t == null) return;
            try
            {
                var r = await _tweaks.RevertAsync(t.Definition.Id);
                Status = r.Message ?? "";
                await LoadAsync();
            }
            catch (Exception ex)
            {
                SetOperationError(ex);
            }
        });
        ApplyAllSafeCommand = new AsyncRelayCommand(async () =>
            await ApplyAllSafeAsync());
        RevertAllCommand = new AsyncRelayCommand(async () =>
            await RevertAllAsync());

        _ = LoadAsync();
    }

    private async Task LoadAsync()
    {
        try
        {
            var states = await _tweaks.GetStatesAsync();
            Tweaks.Clear();
            foreach (var s in states) Tweaks.Add(s);
            BuildGroups();
        }
        catch (Exception ex)
        {
            Status = LocalizationManager.Instance.Format("Opt_LoadError", ex.Message);
        }
    }

    /// <summary>Применяет все применимые безопасные настройки, которые ещё не совпадают с рекомендуемыми.</summary>
    public async Task ApplyAllSafeAsync()
    {
        try
        {
            var ids = Tweaks
                .Where(x => x.Definition.Category == TweakCategory.Safe && x.IsApplicable && !x.IsRecommended)
                .Select(x => x.Definition.Id)
                .ToList();
            if (ids.Count == 0)
            {
                Status = LocalizationManager.Instance.Get("Opt_NothingToApply");
                return;
            }
            var r = await _tweaks.ApplyGroupAsync(ids);
            Status = r.Message ?? "";
            await LoadAsync();
        }
        catch (Exception ex)
        {
            SetOperationError(ex);
        }
    }

    /// <summary>Откатывает все изменения приложения, для которых есть резервные копии.</summary>
    public async Task RevertAllAsync()
    {
        try
        {
            var ids = Tweaks.Select(x => x.Definition.Id).ToList();
            var r = await _tweaks.RevertGroupAsync(ids);
            Status = r.Message ?? "";
            await LoadAsync();
        }
        catch (Exception ex)
        {
            SetOperationError(ex);
        }
    }

    private void SetOperationError(Exception ex)
    {
        Serilog.Log.Error(ex, "Optimization operation failed");
        Status = LocalizationManager.Instance.Format("Opt_OperationError", ex.Message);
    }

    private void BuildGroups()
    {
        Groups.Clear();
        var order = new[]
        {
            TweakGroup.AdsAndRecommendations,
            TweakGroup.Privacy,
            TweakGroup.Copilot,
            TweakGroup.BackgroundApps
        };
        foreach (var group in order)
        {
            var items = Tweaks.Where(t => t.Definition.Group == group).ToList();
            if (items.Count == 0) continue;
            Groups.Add(new OptimizationGroupViewModel(
                group,
                LocalizationManager.Instance.Get($"Opt_Group_{group}"),
                items));
        }
    }

    protected override void OnLanguageChanged()
    {
        _ = LoadAsync();
    }
}

public sealed class OptimizationGroupViewModel
{
    public TweakGroup Key { get; }
    public string Title { get; }
    public ObservableCollection<TweakState> Items { get; }

    public OptimizationGroupViewModel(TweakGroup key, string title, IEnumerable<TweakState> items)
    {
        Key = key;
        Title = title;
        Items = new ObservableCollection<TweakState>(items);
    }
}
