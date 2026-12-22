using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Globalization;
using System.Windows.Data;
using MeiPcAssistant.Core.Contracts;
using MeiPcAssistant.Core.Localization;
using MeiPcAssistant.Core.Models;

namespace MeiPcAssistant.App.ViewModels;

/// <summary>Вкладка «Автономные драйверы»: офлайн-скан и установка из встроенного набора.</summary>
public sealed class OfflineDriversViewModel : ViewModelBase
{
    private readonly IOfflineDriverService _service;
    private readonly List<OfflineDriverMatch> _matches = new();
    private CancellationTokenSource? _operationCts;
    private OfflineDriverLibraryStatus? _libraryStatus;
    private bool _isScanning;
    private bool _isInstalling;
    private bool _hasScanned;
    private bool _statusIsError;
    private string _status = "";
    private string _librarySummary = "";
    private string _excludedSummary = "";
    private string _progressText = "";

    public ObservableCollection<OfflineDriverItemViewModel> Items { get; } = new();
    public ICollectionView ItemsView { get; }

    public bool IsScanning
    {
        get => _isScanning;
        private set
        {
            if (!SetProperty(ref _isScanning, value)) return;
            OnBusyChanged();
        }
    }

    public bool IsInstalling
    {
        get => _isInstalling;
        private set
        {
            if (!SetProperty(ref _isInstalling, value)) return;
            OnBusyChanged();
        }
    }

    public bool IsBusy => IsScanning || IsInstalling;
    public bool IsNotBusy => !IsBusy;
    public bool HasScanned => _hasScanned;
    public bool HasItems => Items.Count > 0;
    public bool ShowItemsEmpty => _hasScanned && !HasItems;
    public bool HasStatus => !string.IsNullOrWhiteSpace(Status);
    public bool HasProgress => !string.IsNullOrWhiteSpace(ProgressText);
    public bool HasExcluded => !string.IsNullOrWhiteSpace(ExcludedSummary);
    public bool IsNotInstalling => !IsInstalling;
    public int InstallableCount => Items.Count(i => i.IsInstallable);
    public bool CanInstallSuitable => !IsBusy && Items.Any(i => i.IsInstallable);
    public int SelectedInstallableCount => Items.Count(i => i.IsInstallable && i.IsSelected);
    public bool CanInstallSelected => !IsBusy && SelectedInstallableCount > 0;

    public string Status
    {
        get => _status;
        private set
        {
            if (!SetProperty(ref _status, value)) return;
            OnPropertyChanged(nameof(HasStatus));
        }
    }

    public bool StatusIsError
    {
        get => _statusIsError;
        private set => SetProperty(ref _statusIsError, value);
    }

    public string LibrarySummary
    {
        get => _librarySummary;
        private set => SetProperty(ref _librarySummary, value);
    }

    public string ExcludedSummary
    {
        get => _excludedSummary;
        private set
        {
            if (!SetProperty(ref _excludedSummary, value)) return;
            OnPropertyChanged(nameof(HasExcluded));
        }
    }

    public string ProgressText
    {
        get => _progressText;
        private set
        {
            if (!SetProperty(ref _progressText, value)) return;
            OnPropertyChanged(nameof(HasProgress));
        }
    }

    public AsyncRelayCommand ScanCommand { get; }
    public AsyncRelayCommand InstallSuitableCommand { get; }
    public RelayCommand CancelCommand { get; }

    public OfflineDriversViewModel(IOfflineDriverService service)
    {
        _service = service;
        var L = LocalizationManager.Instance;
        _librarySummary = L.Get("DriversOffline_StatusIdle");
        ItemsView = CollectionViewSource.GetDefaultView(Items);
        ItemsView.GroupDescriptions.Add(new PropertyGroupDescription(nameof(OfflineDriverItemViewModel.CategoryText)));
        ScanCommand = new AsyncRelayCommand(ScanAsync, () => !IsBusy);
        InstallSuitableCommand = new AsyncRelayCommand(InstallSuitableAsync, () => CanInstallSuitable);
        CancelCommand = new RelayCommand(Cancel, () => IsBusy);
        _ = LoadLibraryStatusAsync();
    }

    private void OnBusyChanged()
    {
        OnPropertyChanged(nameof(IsBusy));
        OnPropertyChanged(nameof(IsNotBusy));
        OnPropertyChanged(nameof(IsNotInstalling));
        OnPropertyChanged(nameof(InstallableCount));
        OnPropertyChanged(nameof(CanInstallSuitable));
        OnPropertyChanged(nameof(SelectedInstallableCount));
        OnPropertyChanged(nameof(CanInstallSelected));
        ScanCommand.RaiseCanExecuteChanged();
        InstallSuitableCommand.RaiseCanExecuteChanged();
        CancelCommand.RaiseCanExecuteChanged();
        System.Windows.Input.CommandManager.InvalidateRequerySuggested();
    }

    public async Task LoadLibraryStatusAsync()
    {
        try
        {
            _libraryStatus = await _service.GetStatusAsync().ConfigureAwait(true);
            UpdateLibraryTexts(_libraryStatus);
        }
        catch (Exception ex)
        {
            LibrarySummary = LocalizationManager.Instance.Format("DriversOffline_LibraryUnavailableFormat", ex.Message);
        }
    }

    public async Task ScanAsync()
    {
        if (IsBusy) return;
        IsScanning = true;
        StatusIsError = false;
        ProgressText = LocalizationManager.Instance.Get("DriversOffline_Scanning");
        Status = "";
        var cts = new CancellationTokenSource();
        _operationCts = cts;
        try
        {
            _libraryStatus = await _service.GetStatusAsync(cts.Token).ConfigureAwait(true);
            UpdateLibraryTexts(_libraryStatus);
            if (_libraryStatus?.IsAvailable != true)
            {
                _matches.Clear();
                RebuildItems();
                Status = LibrarySummary;
                StatusIsError = true;
                return;
            }
            var matches = await _service.ScanAsync(cts.Token).ConfigureAwait(true);
            _matches.Clear();
            _matches.AddRange(matches);
            _hasScanned = true;
            RebuildItems();
            Status = LocalizationManager.Instance.Format("DriversOffline_ScanCompletedFormat", _matches.Count);
            StatusIsError = false;
        }
        catch (OperationCanceledException)
        {
            Status = LocalizationManager.Instance.Get("Drivers_Install_Canceled");
            StatusIsError = true;
        }
        catch (Exception ex)
        {
            _matches.Clear();
            RebuildItems();
            Status = LocalizationManager.Instance.Format("DriversOffline_ScanErrorFormat", ex.Message);
            StatusIsError = true;
        }
        finally
        {
            ProgressText = "";
            IsScanning = false;
            if (ReferenceEquals(_operationCts, cts)) _operationCts = null;
            cts.Dispose();
        }
    }

    public async Task InstallSuitableAsync()
    {
        if (IsBusy) return;
        var items = Items.Where(i => i.IsInstallable).ToList();
        if (items.Count == 0)
        {
            Status = LocalizationManager.Instance.Get("DriversOffline_NoInstallable");
            StatusIsError = true;
            return;
        }
        await InstallItemsAsync(items).ConfigureAwait(true);
    }

    public async Task InstallSelectedAsync()
    {
        if (IsBusy) return;
        var items = Items.Where(i => i.IsInstallable && i.IsSelected).ToList();
        if (items.Count == 0)
        {
            Status = LocalizationManager.Instance.Get("DriversOffline_NoSelected");
            StatusIsError = true;
            return;
        }
        await InstallItemsAsync(items).ConfigureAwait(true);
    }

    public async Task InstallItemAsync(OfflineDriverItemViewModel? item)
    {
        if (item is null || !item.IsInstallable || IsBusy) return;
        await InstallItemsAsync(new[] { item }).ConfigureAwait(true);
    }

    private async Task InstallItemsAsync(IReadOnlyList<OfflineDriverItemViewModel> items)
    {
        if (items.Count == 0 || IsBusy) return;
        IsInstalling = true;
        StatusIsError = false;
        var cts = new CancellationTokenSource();
        _operationCts = cts;
        var successes = 0;
        var failures = 0;
        var anyReboot = false;
        var canceled = false;
        var lastError = "";
        try
        {
            for (var i = 0; i < items.Count; i++)
            {
                var item = items[i];
                Status = LocalizationManager.Instance.Format("DriversOffline_InstallingFormat", item.DeviceName);
                var progress = new Progress<DriverDownloadProgress>(p =>
                {
                    if (string.IsNullOrWhiteSpace(p.Stage)) return;
                    ProgressText = p.Percent.HasValue
                        ? LocalizationManager.Instance.Format(
                            "Drivers_ProgressFormat", p.Stage,
                            p.Percent.Value.ToString("0", CultureInfo.InvariantCulture))
                        : p.Stage;
                });
                try
                {
                    var result = await _service.InstallAsync(item.Match, progress, cts.Token).ConfigureAwait(true);
                    if (result.Succeeded)
                    {
                        successes++;
                        anyReboot |= result.RebootRequired;
                    }
                    else
                    {
                        failures++;
                        lastError = string.IsNullOrWhiteSpace(result.Error)
                            ? LocalizationManager.Instance.Get("Drivers_UnknownValue")
                            : result.Error;
                    }
                }
                catch (OperationCanceledException)
                {
                    canceled = true;
                    break;
                }
            }
            if (canceled)
            {
                Status = LocalizationManager.Instance.Get("Drivers_Install_Canceled");
                StatusIsError = true;
            }
            else
            {
                Status = LocalizationManager.Instance.Format(
                    lastError.Length > 0 ? "DriversOffline_SomeFailed" : "DriversOffline_AllSuccess",
                    successes, failures, lastError);
                if (anyReboot)
                    Status += " " + LocalizationManager.Instance.Get("DriversOffline_RebootRequired");
                StatusIsError = failures > 0;
            }
        }
        catch (OperationCanceledException)
        {
            Status = LocalizationManager.Instance.Get("Drivers_Install_Canceled");
            StatusIsError = true;
        }
        catch (Exception ex)
        {
            Status = LocalizationManager.Instance.Format("DriversOffline_ScanErrorFormat", ex.Message);
            StatusIsError = true;
        }
        finally
        {
            ProgressText = "";
            IsInstalling = false;
            if (ReferenceEquals(_operationCts, cts)) _operationCts = null;
            cts.Dispose();
            if (successes > 0)
            {
                await LoadLibraryStatusAsync().ConfigureAwait(true);
                await RescanAfterInstallAsync().ConfigureAwait(true);
            }
        }
    }

    private async Task RescanAfterInstallAsync()
    {
        if (IsBusy) return;
        try
        {
            var matches = await _service.ScanAsync().ConfigureAwait(true);
            _matches.Clear();
            _matches.AddRange(matches);
            _hasScanned = true;
            RebuildItems();
        }
        catch (Exception ex)
        {
            Serilog.Log.Warning(ex, "Не удалось пересканировать оборудование после установки");
        }
    }

    public void Cancel()
    {
        try
        {
            _operationCts?.Cancel();
        }
        catch (ObjectDisposedException)
        {
        }
    }

    private void RebuildItems()
    {
        Items.Clear();
        foreach (var match in _matches)
        {
            var item = new OfflineDriverItemViewModel(match);
            item.PropertyChanged += OnOfflineItemPropertyChanged;
            Items.Add(item);
        }
        OnPropertyChanged(nameof(HasItems));
        OnPropertyChanged(nameof(ShowItemsEmpty));
        OnPropertyChanged(nameof(HasScanned));
        OnPropertyChanged(nameof(InstallableCount));
        OnPropertyChanged(nameof(CanInstallSuitable));
        InstallSuitableCommand.RaiseCanExecuteChanged();
        OnPropertyChanged(nameof(SelectedInstallableCount));
        OnPropertyChanged(nameof(CanInstallSelected));
    }

    private void OnOfflineItemPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName != nameof(OfflineDriverItemViewModel.IsSelected)) return;
        OnPropertyChanged(nameof(SelectedInstallableCount));
        OnPropertyChanged(nameof(CanInstallSelected));
        System.Windows.Input.CommandManager.InvalidateRequerySuggested();
    }

    private void UpdateLibraryTexts(OfflineDriverLibraryStatus? status)
    {
        if (status is null)
        {
            LibrarySummary = LocalizationManager.Instance.Get("DriversOffline_ManifestMissing");
            ExcludedSummary = "";
            return;
        }
        if (!status.IsAvailable)
        {
            LibrarySummary = LocalizationManager.Instance.Format(
                "DriversOffline_LibraryUnavailableFormat",
                string.IsNullOrWhiteSpace(status.Error) ? LocalizationManager.Instance.Get("DriversOffline_ManifestMissing") : status.Error);
            ExcludedSummary = "";
            return;
        }
        LibrarySummary = LocalizationManager.Instance.Format(
            "DriversOffline_LibraryStatusFormat",
            status.PackageCount,
            FormatSize(status.TotalBytes));
        ExcludedSummary = status.ExclusionCount > 0
            ? LocalizationManager.Instance.Format("DriversOffline_ExcludedFormat", status.ExclusionCount)
            : "";
        if (_hasScanned)
            Status = LocalizationManager.Instance.Format("DriversOffline_ScanCompletedFormat", _matches.Count);
    }

    protected override void OnLanguageChanged()
    {
        var matches = _matches.ToList();
        _matches.Clear();
        _matches.AddRange(matches);
        RebuildItems();
        UpdateLibraryTexts(_libraryStatus);
        if (!_hasScanned && LocalizationManager.Instance.Get("DriversOffline_StatusIdle") is { Length: > 0 } idle
            && string.IsNullOrWhiteSpace(LibrarySummary))
            LibrarySummary = idle;
    }

    private static string FormatSize(long bytes)
    {
        if (bytes <= 0) return "0 B";
        if (bytes >= 1024L * 1024 * 1024) return $"{bytes / (1024.0 * 1024 * 1024):0.##} GB";
        if (bytes >= 1024L * 1024) return $"{bytes / (1024.0 * 1024):0.##} MB";
        if (bytes >= 1024) return $"{bytes / 1024.0:0.##} KB";
        return $"{bytes} B";
    }
}
