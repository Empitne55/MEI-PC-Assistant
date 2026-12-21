using System.Collections.ObjectModel;
using MeiPcAssistant.Core.Contracts;
using MeiPcAssistant.Core.Localization;
using MeiPcAssistant.Core.Models;

namespace MeiPcAssistant.App.ViewModels;

public sealed class AutostartViewModel : ViewModelBase
{
    private readonly IAutostartService _autostart;
    private string _status = LocalizationManager.Instance.Get("Auto_Status_Loading");

    public ObservableCollection<AutostartEntry> Entries { get; } = new();

    public string Status { get => _status; private set => SetProperty(ref _status, value); }

    public AsyncRelayCommand RefreshCommand { get; }

    public AutostartViewModel(IAutostartService autostart)
    {
        _autostart = autostart;
        RefreshCommand = new AsyncRelayCommand(LoadAsync);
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

    protected override void OnLanguageChanged()
    {
        _ = LoadAsync();
    }
}
