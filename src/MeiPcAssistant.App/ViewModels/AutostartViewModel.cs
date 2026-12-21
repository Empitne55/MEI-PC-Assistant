using System.Collections.ObjectModel;
using MeiPcAssistant.Core.Contracts;
using MeiPcAssistant.Core.Localization;
using MeiPcAssistant.Core.Models;

namespace MeiPcAssistant.App.ViewModels;

public sealed class AutostartViewModel : ViewModelBase
{
    private readonly IAutostartService _autostart;
    private string _status = LocalizationManager.Instance.Get("Auto_Status_Loading");
    private bool _isBusy;

    public ObservableCollection<AutostartEntry> Entries { get; } = new();

    public string Status { get => _status; private set => SetProperty(ref _status, value); }
    public bool IsBusy { get => _isBusy; private set => SetProperty(ref _isBusy, value); }

    public AsyncRelayCommand RefreshCommand { get; }
    public AsyncRelayCommand<AutostartEntry> ToggleCommand { get; }

    public AutostartViewModel(IAutostartService autostart)
    {
        _autostart = autostart;
        RefreshCommand = new AsyncRelayCommand(LoadAsync);
        ToggleCommand = new AsyncRelayCommand<AutostartEntry>(ToggleAsync);
        _ = LoadAsync();
    }

    private async Task LoadAsync()
    {
        try
        {
            var entries = await _autostart.GetAutostartEntriesAsync();
            Entries.Clear();
            foreach (var e in entries) Entries.Add(e);
            Status = LocalizationManager.Instance.Format("Auto_Status_Loaded", Entries.Count);
        }
        catch (Exception ex)
        {
            Status = LocalizationManager.Instance.Format("Auto_Status_LoadError", ex.Message);
        }
    }

    private async Task ToggleAsync(AutostartEntry? entry)
    {
        if (entry is null || IsBusy) return;
        IsBusy = true;
        try
        {
            var result = await _autostart.SetEnabledAsync(entry, !entry.Enabled);
            var entries = await _autostart.GetAutostartEntriesAsync();
            Entries.Clear();
            foreach (var e in entries) Entries.Add(e);
            Status = result.Success
                ? result.Message ?? LocalizationManager.Instance.Format("Auto_Status_Loaded", Entries.Count)
                : result.Message ?? LocalizationManager.Instance.Format("Auto_Status_ToggleError", entry.Name, "");
        }
        catch (Exception ex)
        {
            Status = LocalizationManager.Instance.Format("Auto_Status_ToggleError", entry.Name, ex.Message);
        }
        finally
        {
            IsBusy = false;
        }
    }

    protected override void OnLanguageChanged()
    {
        _ = LoadAsync();
    }
}
