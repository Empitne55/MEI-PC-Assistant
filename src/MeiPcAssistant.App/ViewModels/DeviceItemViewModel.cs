using MeiPcAssistant.Core.Drivers;
using MeiPcAssistant.Core.Localization;
using MeiPcAssistant.Core.Models;

namespace MeiPcAssistant.App.ViewModels;

/// <summary>Отображаемая строка списка устройств (локализуется при смене языка пересозданием).</summary>
public sealed class DeviceItemViewModel
{
    public DeviceItemViewModel(DeviceInfo device, DriverUpdateScanResult? updateScan = null)
    {
        Device = device;
        var L = LocalizationManager.Instance;
        Name = string.IsNullOrWhiteSpace(device.Name) ? "—" : device.Name;
        CategoryText = L.Get("DeviceCategory_" + device.Category);
        Manufacturer = device.Manufacturer;
        IsProblem = device.ProblemCode != 0;
        IsMissingDriver = DriverMatcher.IsMissingDriver(device);
        MatchedUpdate = IsMissingDriver
            ? DriverMatcher.FindBestUpdate(device, updateScan?.Updates)
            : null;
        CanInstallDriver = MatchedUpdate is not null && !string.IsNullOrWhiteSpace(MatchedUpdate.UpdateId);

        var parts = new[] { device.DriverVersion, device.DriverDate, device.DriverProvider }
            .Where(s => !string.IsNullOrWhiteSpace(s))
            .ToArray();
        DriverText = parts.Length == 0
            ? L.Get("Device_DriverUnknown")
            : L.Format(
                "Device_DriverFormat",
                parts.ElementAtOrDefault(0) ?? "—",
                parts.ElementAtOrDefault(1) ?? "—",
                parts.ElementAtOrDefault(2) ?? "—");

        StateText = IsMissingDriver
            ? L.Get("Device_State_MissingDriver")
            : IsProblem
                ? L.Format("Device_ProblemFormat", device.ProblemCode)
                : L.Get("Device_State_Ok");
        HardwareIdText = string.IsNullOrWhiteSpace(device.HardwareId)
            ? ""
            : L.Format("Device_HardwareIdFormat", device.HardwareId);

        InstallHint = "";
        if (IsMissingDriver)
        {
            if (MatchedUpdate is not null)
            {
                InstallHint = L.Format("Drivers_InstallAvailableFormat", MatchedUpdate.Title);
            }
            else if (updateScan is null)
            {
                InstallHint = L.Get("Drivers_InstallChecking");
            }
            else if (!updateScan.Succeeded)
            {
                var error = string.IsNullOrWhiteSpace(updateScan.Error)
                    ? L.Get("Drivers_UnknownValue")
                    : updateScan.Error;
                InstallHint = L.Format("Drivers_InstallCheckFailedFormat", error);
            }
            else if (updateScan.Updates.Count == 0)
            {
                InstallHint = L.Get("Drivers_InstallNotFound");
            }
            else
            {
                InstallHint = L.Get("Drivers_InstallNoMatch");
            }
        }

        var source = OfficialDriverSources.Resolve(device);
        SourceName = source.Name;
        SourceUrl = source.Url;
    }

    public DeviceInfo Device { get; }
    public string Name { get; }
    public string CategoryText { get; }
    public string Manufacturer { get; }
    public string DriverText { get; }
    public string StateText { get; }
    public string HardwareIdText { get; }
    public bool IsProblem { get; }
    public bool IsMissingDriver { get; }
    public DriverUpdateInfo? MatchedUpdate { get; }
    public bool CanInstallDriver { get; }
    public string InstallHint { get; }
    public string SourceName { get; }
    public string SourceUrl { get; }
}
