using MeiPcAssistant.Core.Drivers;
using MeiPcAssistant.Core.Localization;
using MeiPcAssistant.Core.Models;

namespace MeiPcAssistant.App.ViewModels;

/// <summary>Отображаемая строка списка устройств (локализуется при смене языка пересозданием).</summary>
public sealed class DeviceItemViewModel
{
    public DeviceItemViewModel(DeviceInfo device, DriverCandidate? matchedCandidate = null, bool searchCompleted = false)
    {
        Device = device;
        var L = LocalizationManager.Instance;
        Name = string.IsNullOrWhiteSpace(device.Name) ? "—" : device.Name;
        CategoryText = L.Get("DeviceCategory_" + device.Category);
        Manufacturer = device.Manufacturer;
        IsProblem = device.ProblemCode != 0;
        IsMissingDriver = DriverMatcher.IsMissingDriver(device);
        MatchedCandidate = IsMissingDriver ? matchedCandidate : null;
        CanInstallDriver = MatchedCandidate is not null && MatchedCandidate.IsInstallable;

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
            if (MatchedCandidate is not null)
            {
                InstallHint = L.Format("Drivers_InstallAvailableFormat", MatchedCandidate.Title);
            }
            else if (!searchCompleted)
                InstallHint = L.Get("Drivers_InstallChecking");
            else
                InstallHint = L.Get("Drivers_InstallNotFound");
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
    public DriverCandidate? MatchedCandidate { get; }
    public bool CanInstallDriver { get; }
    public string InstallHint { get; }
    public string SourceName { get; }
    public string SourceUrl { get; }
}
