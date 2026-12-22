using System.Collections.ObjectModel;
using System.Globalization;
using System.Net.NetworkInformation;
using MeiPcAssistant.Core.Contracts;
using MeiPcAssistant.Core.Drivers;
using MeiPcAssistant.Core.Localization;
using MeiPcAssistant.Core.Models;

namespace MeiPcAssistant.App.ViewModels;

/// <summary>Экран центра драйверов: устройства, официальные источники, загрузка, проверка и установка.</summary>
public sealed class DriversViewModel : ViewModelBase
{
    private const int HistoryLimit = 20;
    private readonly IDeviceInventoryService _inventory;
    private readonly IDriverCenterService _center;
    private readonly IHardwareInfoService _hardware;
    private readonly IWindowsInfoService _windows;
    private readonly IExternalLinkService _links;
    private readonly List<DeviceInfo> _deviceList = new();
    private readonly List<DriverCandidateItemViewModel> _allCandidates = new();
    private readonly List<DriverCandidateItemViewModel> _queue = new();

    private bool _isLoading;
    private bool _isChecking;
    private bool _isInstalling;
    private bool _hasLoadedDevices;
    private bool _searchCompleted;
    private bool _installStatusIsError;
    private bool _showInstallableOnly;
    private bool _lastNetworkAvailable;
    private bool _showOnlinePrompt;
    private readonly System.Windows.Threading.DispatcherTimer _networkTimer;
    private string _deviceError = "";
    private string _devicesStatus;
    private string _updatesStatus;
    private string _installStatus = "";
    private string _searchQuery = "";
    private string _selectedSourceFilter = "";
    private string _allSourcesLabel = "";
    private string _selectedSourceFilterLabel = "";
    private DriverSearchResult? _lastResult;
    private CancellationTokenSource? _operationCts;
    private int _selectedTabIndex;

    public ObservableCollection<DeviceItemViewModel> Devices { get; } = new();
    public ObservableCollection<DeviceItemViewModel> MissingDrivers { get; } = new();
    public ObservableCollection<DriverCandidateItemViewModel> Candidates { get; } = new();
    public ObservableCollection<DriverHistoryItemViewModel> History { get; } = new();
    public ObservableCollection<string> SourceFilters { get; } = new();
    public OfflineDriversViewModel Offline { get; }

    public int SelectedTabIndex
    {
        get => _selectedTabIndex;
        set
        {
            if (!SetProperty(ref _selectedTabIndex, value)) return;
            if (value == 1 && !Offline.IsBusy && !Offline.HasScanned)
                _ = Offline.ScanAsync();
        }
    }

    public bool IsLoading
    {
        get => _isLoading;
        private set
        {
            if (!SetProperty(ref _isLoading, value)) return;
            OnBusyChanged();
        }
    }

    public bool IsChecking
    {
        get => _isChecking;
        private set
        {
            if (!SetProperty(ref _isChecking, value)) return;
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

    public bool IsNotInstalling => !IsInstalling && !IsChecking;
    public bool IsNotBusy => !IsInstalling && !IsChecking;
    public bool IsBusy => IsInstalling || IsChecking;

    public bool HasMissingDrivers => MissingDrivers.Count > 0;
    public bool HasCandidates => Candidates.Count > 0;
    public bool ShowCandidatesEmpty => !HasCandidates;
    public bool HasHistory => History.Count > 0;
    public bool ShowHistoryEmpty => !HasHistory;
    public bool HasQueue => _queue.Count > 0;
    public bool HasInstallStatus => !string.IsNullOrWhiteSpace(InstallStatus);
    public bool ShowOnlinePrompt
    {
        get => _showOnlinePrompt;
        private set => SetProperty(ref _showOnlinePrompt, value);
    }
    public int QueueCount => _queue.Count;

    public string SourcesSummary => _lastResult is null
        ? ""
        : string.Join(Environment.NewLine, _lastResult.Sources.Select(s =>
            string.IsNullOrWhiteSpace(s.Message) ? s.SourceName : $"{s.SourceName}: {s.Message}"));

    public bool HasSourcesSummary => !string.IsNullOrWhiteSpace(SourcesSummary);

    public string QueueSummary => _queue.Count == 0
        ? LocalizationManager.Instance.Get("Drivers_QueueEmpty")
        : LocalizationManager.Instance.Format("Drivers_QueueCountFormat", _queue.Count);

    public string DevicesStatus
    {
        get => _devicesStatus;
        private set => SetProperty(ref _devicesStatus, value);
    }

    public string UpdatesStatus
    {
        get => _updatesStatus;
        private set => SetProperty(ref _updatesStatus, value);
    }

    public string InstallStatus
    {
        get => _installStatus;
        private set
        {
            if (!SetProperty(ref _installStatus, value)) return;
            OnPropertyChanged(nameof(HasInstallStatus));
        }
    }

    public bool InstallStatusIsError
    {
        get => _installStatusIsError;
        private set => SetProperty(ref _installStatusIsError, value);
    }

    public string SearchQuery
    {
        get => _searchQuery;
        set
        {
            if (SetProperty(ref _searchQuery, value ?? "")) ApplyFilter();
        }
    }

    public string SelectedSourceFilter
    {
        get => _selectedSourceFilter;
        set
        {
            var next = value ?? "";
            if (!SetProperty(ref _selectedSourceFilter, next)) return;
            _selectedSourceFilterLabel = next;
            ApplyFilter();
        }
    }

    public bool ShowInstallableOnly
    {
        get => _showInstallableOnly;
        set
        {
            if (SetProperty(ref _showInstallableOnly, value)) ApplyFilter();
        }
    }

    public AsyncRelayCommand RefreshCommand { get; }
    public AsyncRelayCommand CheckUpdatesCommand { get; }
    public AsyncRelayCommand ExportReportCommand { get; }
    public AsyncRelayCommand GoOnlineCommand { get; }
    public RelayCommand CancelOperationCommand { get; }
    public RelayCommand OpenWindowsUpdateCommand { get; }
    public RelayCommand<DeviceItemViewModel> OpenDeviceSourceCommand { get; }
    public RelayCommand<DriverCandidateItemViewModel> OpenCandidateSourceCommand { get; }
    public RelayCommand<DriverCandidateItemViewModel> ToggleQueueCommand { get; }
    public RelayCommand ClearQueueCommand { get; }

    public DriversViewModel(
        IDeviceInventoryService inventory,
        IDriverCenterService center,
        IOfflineDriverService offlineService,
        IHardwareInfoService hardware,
        IWindowsInfoService windows,
        IExternalLinkService links)
    {
        _inventory = inventory;
        _center = center;
        _hardware = hardware;
        _windows = windows;
        _links = links;
        var L = LocalizationManager.Instance;
        _devicesStatus = L.Get("Drivers_DevicesInitial");
        _updatesStatus = L.Get("Drivers_UpdateStatus_NotChecked");
        _allSourcesLabel = L.Get("Drivers_FilterAllSources");
        _selectedSourceFilter = _allSourcesLabel;
        _selectedSourceFilterLabel = _allSourcesLabel;
        SourceFilters.Add(_allSourcesLabel);
        Offline = new OfflineDriversViewModel(offlineService);

        RefreshCommand = new AsyncRelayCommand(LoadDevicesAsync, () => !IsBusy);
        CheckUpdatesCommand = new AsyncRelayCommand(CheckUpdatesAsync, () => !IsBusy);
        ExportReportCommand = new AsyncRelayCommand(ExportReportAsync, () => !IsBusy);
        GoOnlineCommand = new AsyncRelayCommand(GoOnlineAsync, () => !IsBusy);
        CancelOperationCommand = new RelayCommand(CancelOperation);
        OpenWindowsUpdateCommand = new RelayCommand(OpenWindowsUpdate);
        OpenDeviceSourceCommand = new RelayCommand<DeviceItemViewModel>(OpenDeviceSource);
        OpenCandidateSourceCommand = new RelayCommand<DriverCandidateItemViewModel>(OpenCandidateSource);
        ToggleQueueCommand = new RelayCommand<DriverCandidateItemViewModel>(ToggleQueue, item => item?.CanInstall == true && !IsBusy);
        ClearQueueCommand = new RelayCommand(ClearQueue, () => !IsBusy && _queue.Count > 0);

        _lastNetworkAvailable = NetworkInterface.GetIsNetworkAvailable();
        _networkTimer = new System.Windows.Threading.DispatcherTimer
        {
            Interval = TimeSpan.FromSeconds(8)
        };
        _networkTimer.Tick += (_, _) => CheckNetworkTransition();
        _networkTimer.Start();

        _ = LoadDevicesAsync();
        _ = LoadHistoryAsync();
    }

    private void OnBusyChanged()
    {
        OnPropertyChanged(nameof(IsBusy));
        OnPropertyChanged(nameof(IsNotBusy));
        OnPropertyChanged(nameof(IsNotInstalling));
        RefreshCommand.RaiseCanExecuteChanged();
        CheckUpdatesCommand.RaiseCanExecuteChanged();
        ExportReportCommand.RaiseCanExecuteChanged();
        GoOnlineCommand.RaiseCanExecuteChanged();
        ClearQueueCommand.RaiseCanExecuteChanged();
        System.Windows.Input.CommandManager.InvalidateRequerySuggested();
    }

    public Task LoadDevicesAsync() => LoadDevicesCoreAsync(autoCheckMissing: true);

    private async Task LoadDevicesCoreAsync(bool autoCheckMissing)
    {
        if (_isLoading) return;
        IsLoading = true;
        _deviceError = "";
        UpdateDeviceStatus();
        try
        {
            var list = await _inventory.GetDevicesAsync();
            _deviceList.Clear();
            _deviceList.AddRange(list);
            _hasLoadedDevices = true;
        }
        catch (Exception ex)
        {
            _deviceError = ex.Message;
        }
        finally
        {
            IsLoading = false;
            RebuildDevices();
            UpdateDeviceStatus();
            if (autoCheckMissing && !IsChecking && _deviceList.Any(DriverMatcher.IsMissingDriver))
                _ = CheckUpdatesAsync();
        }
    }

    public async Task CheckUpdatesAsync()
    {
        if (IsBusy) return;
        IsChecking = true;
        _searchCompleted = false;
        UpdatesStatus = LocalizationManager.Instance.Get("Drivers_CheckInProgress");
        var cts = new CancellationTokenSource();
        _operationCts = cts;
        string? overrideStatus = null;
        DriverSearchResult? result = null;
        try
        {
            var hardware = await _hardware.GetHardwareInfoAsync(cts.Token);
            var windows = await _windows.GetWindowsInfoAsync(cts.Token);
            var context = new DriverSearchContext
            {
                Hardware = hardware,
                Devices = _deviceList.ToList(),
                WindowsVersion = $"{windows.Caption} {windows.Version}".Trim(),
                WindowsBuild = windows.BuildNumber
            };
            var progress = new Progress<DriverSourceSearchResult>(source =>
            {
                if (!cts.IsCancellationRequested && !string.IsNullOrWhiteSpace(source.SourceName))
                    UpdatesStatus = LocalizationManager.Instance.Format(
                        "Drivers_SourceStatusFormat",
                        source.SourceName,
                        string.IsNullOrWhiteSpace(source.Message) ? Display(source.State) : source.Message);
            });
            result = await _center.SearchAllAsync(context, progress, cts.Token);
            cts.Token.ThrowIfCancellationRequested();
        }
        catch (OperationCanceledException)
        {
            overrideStatus = LocalizationManager.Instance.Get("Drivers_SearchCanceled");
        }
        catch (Exception ex)
        {
            overrideStatus = LocalizationManager.Instance.Format("Drivers_SearchFailedFormat", ex.Message);
        }
        finally
        {
            if (result is not null)
                _lastResult = result;
            _searchCompleted = true;
            IsChecking = false;
            RebuildCandidates();
            RebuildDevices();
            UpdateDeviceStatus();
            UpdateUpdatesStatus();
            if (overrideStatus is not null) UpdatesStatus = overrideStatus;
            if (ReferenceEquals(_operationCts, cts)) _operationCts = null;
            cts.Dispose();
            RefreshCommand.RaiseCanExecuteChanged();
            CheckUpdatesCommand.RaiseCanExecuteChanged();
        }
    }

    public async Task InstallDriverAsync(DeviceItemViewModel? item)
    {
        if (item is null || IsBusy) return;
        var candidate = item.MatchedCandidate;
        if (candidate is null)
        {
            InstallStatus = LocalizationManager.Instance.Get("Drivers_InstallChecking");
            InstallStatusIsError = false;
            await CheckUpdatesAsync();
            var refreshed = MissingDrivers.FirstOrDefault(m =>
                string.Equals(m.Device.InstanceId, item.Device.InstanceId, StringComparison.OrdinalIgnoreCase));
            candidate = refreshed?.MatchedCandidate;
            if (candidate is null)
            {
                InstallStatus = LocalizationManager.Instance.Get("Drivers_InstallNotFound");
                InstallStatusIsError = true;
                return;
            }
        }

        var candidateItem = _allCandidates.FirstOrDefault(c =>
                                string.Equals(c.Candidate.Id, candidate.Id, StringComparison.OrdinalIgnoreCase))
                            ?? new DriverCandidateItemViewModel(candidate);
        await InstallItemsAsync(new[] { candidateItem }, isQueue: false);
    }

    public async Task InstallCandidateAsync(DriverCandidateItemViewModel? item)
    {
        if (item is null || !item.CanInstall || IsBusy) return;
        await InstallItemsAsync(new[] { item }, isQueue: false);
    }

    public async Task InstallQueueAsync()
    {
        if (IsBusy) return;
        var items = _queue.Where(q => q.CanInstall).ToList();
        if (items.Count == 0)
        {
            InstallStatus = LocalizationManager.Instance.Get("Drivers_QueueEmpty");
            InstallStatusIsError = true;
            return;
        }
        await InstallItemsAsync(items, isQueue: true);
    }

    public IReadOnlyList<DriverCandidateItemViewModel> GetInstallableUpdates() =>
        _allCandidates.Where(c => c.CanBatchUpdate).ToList();

    public IReadOnlyList<DriverCandidateItemViewModel> GetSelectedUpdates() =>
        _allCandidates.Where(c => c.CanBatchUpdate && c.IsSelected).ToList();

    public async Task InstallBatchAsync(bool onlySelected)
    {
        if (IsBusy) return;
        var items = onlySelected ? GetSelectedUpdates() : GetInstallableUpdates();
        if (items.Count == 0)
        {
            InstallStatus = LocalizationManager.Instance.Get("Drivers_NoInstallableUpdates");
            InstallStatusIsError = true;
            return;
        }
        await InstallItemsAsync(items, isQueue: false, batch: true);
    }

    private async Task InstallItemsAsync(
        IReadOnlyList<DriverCandidateItemViewModel> items, bool isQueue, bool batch = false)
    {
        if (items.Count == 0 || IsBusy) return;
        IsInstalling = true;
        var cts = new CancellationTokenSource();
        _operationCts = cts;
        var L = LocalizationManager.Instance;
        var successes = 0;
        var failures = 0;
        var anyReboot = false;
        var lastSuccessTitle = "";
        var lastError = "";
        var canceled = false;
        try
        {
            for (var i = 0; i < items.Count; i++)
            {
                var item = items[i];
                InstallStatus = batch
                    ? L.Format("Drivers_BatchProgressFormat", i + 1, items.Count, item.Title)
                    : isQueue
                        ? L.Format("Drivers_QueueProgressFormat", i + 1, items.Count, item.Title)
                        : L.Get("Drivers_InstallInProgress");
                InstallStatusIsError = false;
                var progress = new Progress<DriverDownloadProgress>(p =>
                {
                    if (string.IsNullOrWhiteSpace(p.Stage)) return;
                    InstallStatus = p.Percent.HasValue
                        ? L.Format("Drivers_ProgressFormat", p.Stage, p.Percent.Value.ToString("0", CultureInfo.InvariantCulture))
                        : p.Stage;
                });
                try
                {
                    var result = await _center.InstallAsync(item.Candidate, progress, cts.Token);
                    if (result.Succeeded)
                    {
                        successes++;
                        anyReboot |= result.RebootRequired;
                        lastSuccessTitle = result.InstalledTitles.Count > 0
                            ? string.Join(", ", result.InstalledTitles)
                            : item.Title;
                        item.IsQueued = false;
                        _queue.Remove(item);
                    }
                    else
                    {
                        failures++;
                        lastError = string.IsNullOrWhiteSpace(result.Error)
                            ? L.Get("Drivers_UnknownValue")
                            : result.Error;
                    }
                }
                catch (OperationCanceledException)
                {
                    canceled = true;
                    break;
                }
            }

            if (isQueue)
            {
                InstallStatus = canceled
                    ? L.Get("Drivers_Install_Canceled")
                    : L.Format("Drivers_QueueCompletedFormat", successes, failures);
                InstallStatusIsError = canceled || failures > 0;
            }
            else if (batch)
            {
                InstallStatus = canceled
                    ? L.Format("Drivers_InstallBatchCanceledFormat", successes, failures)
                    : L.Format("Drivers_InstallBatchSummaryFormat", successes, failures);
                if (anyReboot)
                    InstallStatus += " " + L.Get("Drivers_BatchRebootNote");
                if (!string.IsNullOrWhiteSpace(lastError))
                    InstallStatus += " " + lastError;
                InstallStatusIsError = canceled || failures > 0;
            }
            else if (successes > 0)
            {
                InstallStatus = anyReboot
                    ? L.Format("Drivers_InstallSuccessRebootFormat", lastSuccessTitle)
                    : L.Format("Drivers_InstallSuccessFormat", lastSuccessTitle);
                InstallStatusIsError = false;
            }
            else if (canceled)
            {
                InstallStatus = L.Get("Drivers_Install_Canceled");
                InstallStatusIsError = true;
            }
            else
            {
                InstallStatus = L.Format("Drivers_InstallFailedFormat",
                    string.IsNullOrWhiteSpace(lastError) ? L.Get("Drivers_UnknownValue") : lastError);
                InstallStatusIsError = true;
            }
        }
        catch (OperationCanceledException)
        {
            InstallStatus = L.Get("Drivers_Install_Canceled");
            InstallStatusIsError = true;
        }
        catch (Exception ex)
        {
            InstallStatus = L.Format("Drivers_InstallFailedFormat", ex.Message);
            InstallStatusIsError = true;
        }
        finally
        {
            IsInstalling = false;
            if (ReferenceEquals(_operationCts, cts)) _operationCts = null;
            cts.Dispose();
            UpdateQueueState();
            await LoadHistoryAsync();
            if (successes > 0)
            {
                await LoadDevicesCoreAsync(autoCheckMissing: false);
                await CheckUpdatesAsync();
            }
        }
    }

    public async Task ExportReportAsync()
    {
        if (IsBusy) return;
        if (_lastResult is null)
        {
            InstallStatus = LocalizationManager.Instance.Get("Drivers_NoCandidates");
            InstallStatusIsError = true;
            return;
        }
        try
        {
            var path = await _center.ExportReportAsync(_lastResult);
            InstallStatus = LocalizationManager.Instance.Format("Drivers_ExportDoneFormat", path);
            InstallStatusIsError = false;
        }
        catch (Exception ex)
        {
            InstallStatus = LocalizationManager.Instance.Format("Drivers_ExportFailedFormat", ex.Message);
            InstallStatusIsError = true;
        }
    }

    private void CheckNetworkTransition()
    {
        var available = NetworkInterface.GetIsNetworkAvailable();
        if (!_lastNetworkAvailable && available && SelectedTabIndex == 1)
        {
            _lastNetworkAvailable = true;
            ShowOnlinePrompt = true;
            UpdatesStatus = LocalizationManager.Instance.Get("Drivers_UpdateStatus_NotChecked");
            return;
        }
        _lastNetworkAvailable = available;
    }

    private async Task GoOnlineAsync()
    {
        ShowOnlinePrompt = false;
        SelectedTabIndex = 0;
        await CheckUpdatesAsync();
    }

    private void CancelOperation()
    {
        try
        {
            _operationCts?.Cancel();
        }
        catch (ObjectDisposedException)
        {
        }
    }

    private async Task LoadHistoryAsync()
    {
        try
        {
            var records = await _center.GetHistoryAsync(HistoryLimit);
            History.Clear();
            foreach (var record in records)
                History.Add(new DriverHistoryItemViewModel(record));
            OnPropertyChanged(nameof(HasHistory));
            OnPropertyChanged(nameof(ShowHistoryEmpty));
        }
        catch (Exception ex)
        {
            Serilog.Log.Warning(ex, "Не удалось загрузить историю драйверов");
        }
    }

    private void ToggleQueue(DriverCandidateItemViewModel? item)
    {
        if (item is null || !item.CanInstall || IsBusy) return;
        if (item.IsQueued)
        {
            item.IsQueued = false;
            _queue.Remove(item);
        }
        else
        {
            item.IsQueued = true;
            if (!_queue.Contains(item)) _queue.Add(item);
        }
        UpdateQueueState();
    }

    private void ClearQueue()
    {
        foreach (var item in _queue)
            item.IsQueued = false;
        _queue.Clear();
        UpdateQueueState();
    }

    private void UpdateQueueState()
    {
        OnPropertyChanged(nameof(QueueSummary));
        OnPropertyChanged(nameof(HasQueue));
        OnPropertyChanged(nameof(QueueCount));
        ClearQueueCommand.RaiseCanExecuteChanged();
    }

    private void OpenWindowsUpdate()
    {
        if (!_links.Open("ms-settings:windowsupdate"))
            UpdatesStatus = LocalizationManager.Instance.Format(
                "Drivers_OpenLinkFailed", "ms-settings:windowsupdate");
    }

    private void OpenDeviceSource(DeviceItemViewModel? item)
    {
        if (item is null || string.IsNullOrWhiteSpace(item.SourceUrl)) return;
        if (!_links.Open(item.SourceUrl))
            DevicesStatus = LocalizationManager.Instance.Format("Drivers_OpenLinkFailed", item.SourceUrl);
    }

    private void OpenCandidateSource(DriverCandidateItemViewModel? item)
    {
        if (item is null || string.IsNullOrWhiteSpace(item.InfoUrl)) return;
        if (!_links.Open(item.InfoUrl))
            UpdatesStatus = LocalizationManager.Instance.Format("Drivers_OpenLinkFailed", item.InfoUrl);
    }

    private DriverCandidate? FindCandidateForDevice(DeviceInfo device)
    {
        if (!DriverMatcher.IsMissingDriver(device) || !_searchCompleted) return null;
        var deviceIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var id in device.HardwareIds.Concat(device.CompatibleIds))
            if (!string.IsNullOrWhiteSpace(id)) deviceIds.Add(id.Trim());

        return _allCandidates
            .Select(x => x.Candidate)
            .Where(c => c.IsInstallable)
            .Select(c => new
            {
                Candidate = c,
                Hardware = c.HardwareIds.Any(h => deviceIds.Contains(h.Trim())),
                Instance = !string.IsNullOrWhiteSpace(c.DeviceInstanceId)
                           && string.Equals(c.DeviceInstanceId, device.InstanceId, StringComparison.OrdinalIgnoreCase)
            })
            .Where(x => x.Hardware || x.Instance)
            .OrderByDescending(x => x.Hardware)
            .ThenByDescending(x => x.Candidate.ReleaseDate, StringComparer.OrdinalIgnoreCase)
            .Select(x => x.Candidate)
            .FirstOrDefault();
    }

    private void RebuildDevices()
    {
        Devices.Clear();
        MissingDrivers.Clear();
        foreach (var device in _deviceList
                     .Where(d => !string.IsNullOrWhiteSpace(d.Name))
                     .OrderByDescending(d => d.ProblemCode != 0)
                     .ThenBy(d => d.Name, StringComparer.InvariantCultureIgnoreCase))
        {
            var item = new DeviceItemViewModel(device, FindCandidateForDevice(device), _searchCompleted);
            Devices.Add(item);
            if (item.IsMissingDriver)
                MissingDrivers.Add(item);
        }
        OnPropertyChanged(nameof(HasMissingDrivers));
    }

    private void RebuildCandidates()
    {
        var queuedIds = _queue.Select(q => q.Candidate.Id).ToHashSet(StringComparer.OrdinalIgnoreCase);
        _allCandidates.Clear();
        if (_lastResult is not null)
        {
            foreach (var candidate in _lastResult.Candidates
                         .Where(IsActionableCandidate)
                         .OrderByDescending(c => c.IsInstallable)
                         .ThenByDescending(c => c.IsUpdateAvailable)
                         .ThenBy(c => c.Title, StringComparer.InvariantCultureIgnoreCase))
            {
                var candidateItem = new DriverCandidateItemViewModel(
                    candidate, queuedIds.Contains(candidate.Id));
                candidateItem.PropertyChanged += OnCandidatePropertyChanged;
                _allCandidates.Add(candidateItem);
            }
        }

        var L = LocalizationManager.Instance;
        _allSourcesLabel = L.Get("Drivers_FilterAllSources");
        var previousLabel = _selectedSourceFilterLabel;
        var labels = new List<string> { _allSourcesLabel };
        foreach (var name in _allCandidates.Select(c => c.SourceName)
                     .Where(n => !string.IsNullOrWhiteSpace(n))
                     .Distinct(StringComparer.OrdinalIgnoreCase)
                     .OrderBy(n => n, StringComparer.InvariantCultureIgnoreCase))
            if (!labels.Contains(name, StringComparer.OrdinalIgnoreCase)) labels.Add(name);
        SourceFilters.Clear();
        foreach (var label in labels) SourceFilters.Add(label);
        if (!labels.Contains(previousLabel, StringComparer.OrdinalIgnoreCase))
            previousLabel = _allSourcesLabel;
        _selectedSourceFilter = previousLabel;
        _selectedSourceFilterLabel = previousLabel;
        OnPropertyChanged(nameof(SelectedSourceFilter));

        _queue.Clear();
        _queue.AddRange(_allCandidates.Where(c => c.IsQueued));
        UpdateQueueState();
        ApplyFilter();
    }

    private void OnCandidatePropertyChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(DriverCandidateItemViewModel.IsSelected))
            System.Windows.Input.CommandManager.InvalidateRequerySuggested();
    }

    private static bool IsActionableCandidate(DriverCandidate candidate)
        => candidate.IsUpdateAvailable || string.IsNullOrWhiteSpace(candidate.CurrentVersion);

    private void ApplyFilter()
    {
        Candidates.Clear();
        var query = SearchQuery.Trim();
        var allLabel = string.IsNullOrWhiteSpace(_selectedSourceFilterLabel)
            ? _allSourcesLabel
            : _selectedSourceFilterLabel;
        foreach (var item in _allCandidates)
        {
            if (ShowInstallableOnly && !item.CanInstall) continue;
            if (!string.Equals(item.SourceName, allLabel, StringComparison.OrdinalIgnoreCase)
                && !string.Equals(item.SourceName, _selectedSourceFilter, StringComparison.OrdinalIgnoreCase))
            {
                if (!string.Equals(_selectedSourceFilter, allLabel, StringComparison.OrdinalIgnoreCase))
                    continue;
            }
            if (query.Length > 0 && !item.SearchText.Contains(query, StringComparison.OrdinalIgnoreCase))
                continue;
            Candidates.Add(item);
        }
        OnPropertyChanged(nameof(HasCandidates));
        OnPropertyChanged(nameof(ShowCandidatesEmpty));
    }

    private void UpdateDeviceStatus()
    {
        var L = LocalizationManager.Instance;
        if (IsLoading)
        {
            DevicesStatus = L.Get("Drivers_DevicesLoading");
            return;
        }
        if (!string.IsNullOrEmpty(_deviceError))
        {
            DevicesStatus = L.Format("Drivers_DevicesLoadFailed", _deviceError);
            return;
        }
        if (!_hasLoadedDevices)
        {
            DevicesStatus = L.Get("Drivers_DevicesInitial");
            return;
        }

        var problems = _deviceList.Count(d => d.ProblemCode != 0);
        DevicesStatus = _deviceList.Count == 0
            ? L.Get("Drivers_DevicesEmpty")
            : L.Format("Drivers_DevicesLoaded", _deviceList.Count, problems);
    }

    private void UpdateUpdatesStatus()
    {
        var L = LocalizationManager.Instance;
        if (IsChecking)
        {
            UpdatesStatus = L.Get("Drivers_CheckInProgress");
            return;
        }
        if (_lastResult is null)
        {
            UpdatesStatus = L.Get("Drivers_UpdateStatus_NotChecked");
            return;
        }

        var text = _allCandidates.Count == 0
            ? L.Get("Drivers_NoCandidates")
            : L.Format("Drivers_SearchCompletedFormat",
                _allCandidates.Count, _lastResult.FailedSourceCount);
        UpdatesStatus = text + " · " + L.Format("Drivers_CheckedAtFormat", _lastResult.CheckedAt);
        OnPropertyChanged(nameof(SourcesSummary));
        OnPropertyChanged(nameof(HasSourcesSummary));
    }

    private static string Display(DriverSourceState state) => state switch
    {
        DriverSourceState.Ok => "OK",
        DriverSourceState.NoResults => "—",
        DriverSourceState.Unsupported => "—",
        DriverSourceState.Error => "!",
        _ => ""
    };

    protected override void OnLanguageChanged()
    {
        InstallStatus = "";
        InstallStatusIsError = false;
        RebuildCandidates();
        RebuildDevices();
        UpdateDeviceStatus();
        UpdateUpdatesStatus();
        UpdateQueueState();
    }
}
