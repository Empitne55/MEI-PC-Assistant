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
            var r = await _tweaks.ApplyAsync(t.Definition.Id);
            Status = r.Message ?? "";
            await LoadAsync();
        });
        RevertTweakCommand = new AsyncRelayCommand<TweakState>(async t =>
        {
            if (t == null) return;
            var r = await _tweaks.RevertAsync(t.Definition.Id);
            Status = r.Message ?? "";
            await LoadAsync();
        });
        ApplyAllSafeCommand = new AsyncRelayCommand(async () =>
        {
            var ids = Tweaks.Where(x => x.Definition.Category == TweakCategory.Safe).Select(x => x.Definition.Id).ToList();
            var r = await _tweaks.ApplyGroupAsync(ids);
            Status = r.Message ?? "";
            await LoadAsync();
        });
        RevertAllCommand = new AsyncRelayCommand(async () =>
        {
            var ids = Tweaks.Select(x => x.Definition.Id).ToList();
            var r = await _tweaks.RevertGroupAsync(ids);
            Status = r.Message ?? "";
            await LoadAsync();
        });

        _ = LoadAsync();
    }

    private async Task LoadAsync()
    {
        try
        {
            var states = await _tweaks.GetStatesAsync();
            Tweaks.Clear();
            foreach (var s in states) Tweaks.Add(s);
        }
        catch (Exception ex)
        {
            Status = LocalizationManager.Instance.Format("Opt_LoadError", ex.Message);
        }
    }

    protected override void OnLanguageChanged()
    {
        _ = LoadAsync();
    }
}
