using System.Collections.ObjectModel;
using MeiGamingOptimizer.Core.Contracts;
using MeiGamingOptimizer.Core.Models;

namespace MeiGamingOptimizer.App.ViewModels;

public sealed class AutostartViewModel : ViewModelBase
{
    private readonly IAutostartService _autostart;
    private string _status = "Загрузка…";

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
            Status = $"Записей автозагрузки: {Entries.Count}";
        }
        catch (Exception ex)
        {
            Status = "Не удалось прочитать автозагрузку: " + ex.Message;
        }
    }
}
