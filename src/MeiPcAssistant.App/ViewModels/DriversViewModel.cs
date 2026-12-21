using System.Collections.ObjectModel;
using MeiPcAssistant.Core.Contracts;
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
    private bool _hasLoadedDevices;
    private string _deviceError = "";
    private DriverUpdateScanResult? _lastCheck;
    private string _devicesStatus;
    private string _updatesStatus;

    public ObservableCollection<DeviceItemViewModel> Devices { get; } = new();
    public ObservableCollection<DriverUpdateItemViewModel> Updates { get; } = new();

    public bool IsLoading
    {
        get => _isLoading;
        private set => SetProperty(ref _isLoading, value);
    }

    public bool IsChecking
    {
        get => _isChecking;
        private set => SetProperty(ref _isChecking, value);
    }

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

        RefreshCommand = new AsyncRelayCommand(LoadDevicesAsync, () => !IsLoading);
        CheckUpdatesCommand = new AsyncRelayCommand(CheckUpdatesAsync, () => !IsChecking);
        OpenWindowsUpdateCommand = new RelayCommand(OpenWindowsUpdate);
        OpenDeviceSourceCommand = new RelayCommand<DeviceItemViewModel>(OpenDeviceSource);

        _ = LoadDevicesAsync();
    }

    public async Task LoadDevicesAsync()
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
        }
    }

    public async Task CheckUpdatesAsync()
    {
        if (_isChecking) return;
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
            RebuildUpdates();
            UpdateUpdateStatus();
            CheckUpdatesCommand.RaiseCanExecuteChanged();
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
        foreach (var device in _deviceList
                     .OrderByDescending(d => d.ProblemCode != 0)
                     .ThenBy(d => d.Name, StringComparer.InvariantCultureIgnoreCase))
            Devices.Add(new DeviceItemViewModel(device));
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
        RebuildDevices();
        RebuildUpdates();
        UpdateDeviceStatus();
        UpdateUpdateStatus();
    }
}
