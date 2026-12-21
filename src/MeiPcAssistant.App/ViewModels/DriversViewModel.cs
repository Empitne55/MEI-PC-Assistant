using System.Collections.ObjectModel;
using MeiPcAssistant.Core.Contracts;
using MeiPcAssistant.Core.Drivers;
using MeiPcAssistant.Core.Localization;
using MeiPcAssistant.Core.Models;

namespace MeiPcAssistant.App.ViewModels;

public sealed class DriversViewModel : ViewModelBase
{
    private readonly IDeviceInventoryService _inventory;
    private readonly IDriverUpdateService _updateService;
    private readonly IExternalLinkService _links;
    private readonly List<DeviceInfo> _deviceList = new();

    private bool _isLoading;
    private bool _isChecking;
    private bool _isInstalling;
    private bool _hasLoadedDevices;
    private string _deviceError = "";
    private DriverUpdateScanResult? _lastCheck;
    private string _devicesStatus;
    private string _updatesStatus;
    private string _installStatus = "";
    private bool _installStatusIsError;

    public ObservableCollection<DeviceItemViewModel> Devices { get; } = new();
    public ObservableCollection<DeviceItemViewModel> MissingDrivers { get; } = new();
    public ObservableCollection<DriverUpdateItemViewModel> Updates { get; } = new();

    public bool IsLoading
    {
        get => _isLoading;
        private set
        {
            if (SetProperty(ref _isLoading, value))
                RefreshCommand.RaiseCanExecuteChanged();
        }
    }

    public bool IsChecking
    {
        get => _isChecking;
        private set
        {
            if (SetProperty(ref _isChecking, value))
            {
                CheckUpdatesCommand.RaiseCanExecuteChanged();
                OnPropertyChanged(nameof(IsNotInstalling));
            }
        }
    }

    public bool IsInstalling
    {
        get => _isInstalling;
        private set
        {
            if (!SetProperty(ref _isInstalling, value)) return;
            OnPropertyChanged(nameof(IsNotInstalling));
            RefreshCommand.RaiseCanExecuteChanged();
            CheckUpdatesCommand.RaiseCanExecuteChanged();
        }
    }

    public bool IsNotInstalling => !IsInstalling && !IsChecking;

    public bool HasMissingDrivers => MissingDrivers.Count > 0;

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

    public bool HasInstallStatus => !string.IsNullOrWhiteSpace(InstallStatus);

    public bool InstallStatusIsError
    {
        get => _installStatusIsError;
        private set => SetProperty(ref _installStatusIsError, value);
    }

    public AsyncRelayCommand RefreshCommand { get; }
    public AsyncRelayCommand CheckUpdatesCommand { get; }
    public RelayCommand OpenWindowsUpdateCommand { get; }
    public RelayCommand<DeviceItemViewModel> OpenDeviceSourceCommand { get; }

    public DriversViewModel(
        IDeviceInventoryService inventory,
        IDriverUpdateService updateService,
        IExternalLinkService links)
    {
        _inventory = inventory;
        _updateService = updateService;
        _links = links;

        _devicesStatus = LocalizationManager.Instance.Get("Drivers_DevicesInitial");
        _updatesStatus = LocalizationManager.Instance.Get("Drivers_UpdateStatus_NotChecked");

        RefreshCommand = new AsyncRelayCommand(LoadDevicesAsync, () => !IsLoading && !IsInstalling);
        CheckUpdatesCommand = new AsyncRelayCommand(CheckUpdatesAsync, () => !IsChecking && !IsInstalling);
        OpenWindowsUpdateCommand = new RelayCommand(OpenWindowsUpdate);
        OpenDeviceSourceCommand = new RelayCommand<DeviceItemViewModel>(OpenDeviceSource);

        _ = LoadDevicesAsync();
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
            RefreshCommand.RaiseCanExecuteChanged();

            if (autoCheckMissing && !IsChecking && _deviceList.Any(DriverMatcher.IsMissingDriver))
                _ = CheckUpdatesAsync();
        }
    }

    public async Task CheckUpdatesAsync()
    {
        if (_isChecking || IsInstalling) return;
        IsChecking = true;
        UpdatesStatus = LocalizationManager.Instance.Get("Drivers_CheckInProgress");
        try
        {
            _lastCheck = await _updateService.CheckWindowsUpdateAsync();
        }
        catch (Exception ex)
        {
            _lastCheck = new DriverUpdateScanResult
            {
                Succeeded = false,
                Error = ex.Message,
                CheckedAt = DateTime.Now
            };
        }
        finally
        {
            IsChecking = false;
            RebuildDevices();
            RebuildUpdates();
            UpdateDeviceStatus();
            UpdateUpdateStatus();
            CheckUpdatesCommand.RaiseCanExecuteChanged();
            RefreshCommand.RaiseCanExecuteChanged();
        }
    }

    public async Task InstallDriverAsync(DeviceItemViewModel? item)
    {
        if (item is null || IsInstalling) return;

        if (item.MatchedUpdate is null)
        {
            if (IsChecking) return;
            InstallStatus = LocalizationManager.Instance.Get("Drivers_InstallChecking");
            InstallStatusIsError = false;
            await CheckUpdatesAsync();

            var refreshed = MissingDrivers.FirstOrDefault(m =>
                string.Equals(m.Device.InstanceId, item.Device.InstanceId, StringComparison.OrdinalIgnoreCase));
            if (refreshed?.MatchedUpdate is null)
            {
                if (_lastCheck is { Succeeded: false })
                {
                    var error = string.IsNullOrWhiteSpace(_lastCheck.Error)
                        ? LocalizationManager.Instance.Get("Drivers_UnknownValue")
                        : _lastCheck.Error;
                    InstallStatus = LocalizationManager.Instance.Format("Drivers_InstallCheckFailedFormat", error);
                    InstallStatusIsError = true;
                }
                else
                {
                    InstallStatus = LocalizationManager.Instance.Get("Drivers_InstallNoMatch");
                    InstallStatusIsError = false;
                }
                return;
            }
            item = refreshed;
        }

        await InstallUpdatesAsync(
            new[] { item.MatchedUpdate.UpdateId },
            item.Name,
            item.Device.InstanceId);
    }

    public async Task InstallUpdateAsync(DriverUpdateItemViewModel? item)
    {
        if (item is null || !item.CanInstall || IsInstalling) return;
        await InstallUpdatesAsync(new[] { item.Update.UpdateId }, item.Title, null);
    }

    private async Task InstallUpdatesAsync(
        IReadOnlyCollection<string> updateIds,
        string targetName,
        string? deviceInstanceId)
    {
        if (IsInstalling) return;
        IsInstalling = true;
        InstallStatus = LocalizationManager.Instance.Get("Drivers_InstallInProgress");
        InstallStatusIsError = false;
        try
        {
            var result = await _updateService.InstallDriversAsync(updateIds);
            if (!result.Succeeded)
            {
                var error = string.IsNullOrWhiteSpace(result.Error)
                    ? LocalizationManager.Instance.Get("Drivers_UnknownValue")
                    : result.Error;
                InstallStatus = LocalizationManager.Instance.Format("Drivers_InstallFailedFormat", error);
                InstallStatusIsError = true;
                return;
            }

            var title = result.InstalledTitles.Count > 0
                ? string.Join(", ", result.InstalledTitles)
                : targetName;

            _lastCheck?.Updates.RemoveAll(u =>
                updateIds.Contains(u.UpdateId, StringComparer.OrdinalIgnoreCase));

            await LoadDevicesCoreAsync(autoCheckMissing: false);

            var stillMissing = deviceInstanceId is not null && _deviceList.Any(d =>
                string.Equals(d.InstanceId, deviceInstanceId, StringComparison.OrdinalIgnoreCase)
                && DriverMatcher.IsMissingDriver(d));

            if (!result.RebootRequired && stillMissing)
            {
                InstallStatus = LocalizationManager.Instance.Format("Drivers_InstallIncompleteFormat", title);
                InstallStatusIsError = true;
            }
            else if (result.RebootRequired)
            {
                InstallStatus = LocalizationManager.Instance.Format("Drivers_InstallSuccessRebootFormat", title);
                InstallStatusIsError = false;
            }
            else
            {
                InstallStatus = LocalizationManager.Instance.Format("Drivers_InstallSuccessFormat", title);
                InstallStatusIsError = false;
            }
        }
        catch (Exception ex)
        {
            InstallStatus = LocalizationManager.Instance.Format("Drivers_InstallFailedFormat", ex.Message);
            InstallStatusIsError = true;
        }
        finally
        {
            IsInstalling = false;
            RebuildUpdates();
            UpdateUpdateStatus();
        }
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

    private void RebuildDevices()
    {
        Devices.Clear();
        MissingDrivers.Clear();
        foreach (var device in _deviceList
                     .OrderByDescending(d => d.ProblemCode != 0)
                     .ThenBy(d => d.Name, StringComparer.InvariantCultureIgnoreCase))
        {
            var item = new DeviceItemViewModel(device, _lastCheck);
            Devices.Add(item);
            if (item.IsMissingDriver)
                MissingDrivers.Add(item);
        }
        OnPropertyChanged(nameof(HasMissingDrivers));
    }

    private void RebuildUpdates()
    {
        Updates.Clear();
        if (_lastCheck is null) return;
        foreach (var update in _lastCheck.Updates)
            Updates.Add(new DriverUpdateItemViewModel(update));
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

    private void UpdateUpdateStatus()
    {
        var L = LocalizationManager.Instance;
        if (IsChecking)
        {
            UpdatesStatus = L.Get("Drivers_CheckInProgress");
            return;
        }
        if (_lastCheck is null)
        {
            UpdatesStatus = L.Get("Drivers_UpdateStatus_NotChecked");
            return;
        }
        if (!_lastCheck.Succeeded)
        {
            var error = string.IsNullOrWhiteSpace(_lastCheck.Error)
                ? L.Get("Drivers_UnknownValue")
                : _lastCheck.Error;
            UpdatesStatus = L.Format("Drivers_CheckFailed", error);
            return;
        }

        var text = _lastCheck.Updates.Count == 0
            ? L.Get("Drivers_NoUpdatesFound")
            : L.Format("Drivers_UpdatesFound", _lastCheck.Updates.Count);
        UpdatesStatus = text + " · " + L.Format("Drivers_CheckedAtFormat", _lastCheck.CheckedAt);
    }

    protected override void OnLanguageChanged()
    {
        InstallStatus = "";
        InstallStatusIsError = false;
        RebuildDevices();
        RebuildUpdates();
        UpdateDeviceStatus();
        UpdateUpdateStatus();
    }
}
