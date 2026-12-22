using MeiPcAssistant.Core.Enums;
using MeiPcAssistant.Core.Localization;
using MeiPcAssistant.Core.Models;
using System.ComponentModel;

namespace MeiPcAssistant.App.ViewModels;

/// <summary>Строка автономного драйвера: устройство, пакет, состояние и сведения.</summary>
public sealed class OfflineDriverItemViewModel : INotifyPropertyChanged
{
    private bool _isSelected;

    public OfflineDriverItemViewModel(OfflineDriverMatch match)
    {
        Match = match;
        var L = LocalizationManager.Instance;
        var device = match.Device;
        var package = match.Package;
        Name = string.IsNullOrWhiteSpace(device.Name) ? "—" : device.Name;
        DeviceName = Name;
        CategoryText = Enum.TryParse<DeviceCategory>(device.Category.ToString(), true, out var category)
            ? L.Get("DeviceCategory_" + category)
            : device.Category.ToString();
        Manufacturer = string.IsNullOrWhiteSpace(device.Manufacturer) ? L.Get("DriversOffline_Unknown") : device.Manufacturer;
        CurrentVersion = string.IsNullOrWhiteSpace(device.DriverVersion) ? L.Get("DriversOffline_Unknown") : device.DriverVersion;
        AvailableVersion = package is null || string.IsNullOrWhiteSpace(package.DriverVersion)
            ? L.Get("DriversOffline_Unknown")
            : package.DriverVersion;
        VersionText = L.Format("DriversOffline_CurrentFormat", CurrentVersion) + Environment.NewLine
                      + L.Format("DriversOffline_AvailableFormat", AvailableVersion);
        StateText = match.State switch
        {
            OfflineDriverState.Missing => L.Get("DriversOffline_StateMissing"),
            OfflineDriverState.UpdateAvailable => L.Get("DriversOffline_StateUpdate"),
            OfflineDriverState.ProblemDevice => L.Get("DriversOffline_StateProblem"),
            OfflineDriverState.Unmatched => L.Get("DriversOffline_StateUnmatched"),
            _ => L.Get("DriversOffline_StateCurrent")
        };
        HardwareIdText = !string.IsNullOrWhiteSpace(match.MatchingHardwareId)
            ? match.MatchingHardwareId
            : string.Join("; ", device.HardwareIds.Concat(device.CompatibleIds).Where(id => !string.IsNullOrWhiteSpace(id)).Take(4));
        PackageTitle = package is null
            ? L.Get("DriversOffline_StateUnmatched")
            : string.IsNullOrWhiteSpace(package.Name) ? package.Id : package.Name;
        Vendor = package?.Vendor ?? "";
        License = package?.License ?? "";
        LicenseUrl = package?.LicenseUrl ?? "";
        SourceUrl = package?.SourceUrl ?? "";
        PackageFacts = package is null
            ? ""
            : string.Join(" · ", new[] { Vendor, License, FormatSize(package.SizeBytes) }.Where(s => !string.IsNullOrWhiteSpace(s)));
        Notes = package?.Notes ?? "";
        DetailsText = L.Format(
            "DriversOffline_DetailsFormat",
            Name,
            PackageTitle,
            string.IsNullOrWhiteSpace(Vendor) ? L.Get("DriversOffline_Unknown") : Vendor,
            AvailableVersion,
            CategoryText,
            string.IsNullOrWhiteSpace(HardwareIdText) ? L.Get("DriversOffline_Unknown") : HardwareIdText,
            string.IsNullOrWhiteSpace(License)
                ? L.Get("DriversOffline_Unknown")
                : string.IsNullOrWhiteSpace(LicenseUrl) ? License : $"{License} — {LicenseUrl}",
            string.IsNullOrWhiteSpace(SourceUrl) ? L.Get("DriversOffline_Unknown") : SourceUrl,
            string.IsNullOrWhiteSpace(Notes) ? match.IsInstallable
                ? L.Get("DriversOffline_MatchedHardwareId")
                : StateText : Notes);
    }

    public OfflineDriverMatch Match { get; }
    public string Name { get; }
    public string DeviceName { get; }
    public string CategoryText { get; }
    public string Manufacturer { get; }
    public string CurrentVersion { get; }
    public string AvailableVersion { get; }
    public string VersionText { get; }
    public string StateText { get; }
    public string HardwareIdText { get; }
    public string PackageTitle { get; }
    public string Vendor { get; }
    public string PackageFacts { get; }
    public string License { get; }
    public string LicenseUrl { get; }
    public string SourceUrl { get; }
    public string Notes { get; }
    public string DetailsText { get; }
    public bool IsInstallable => Match.IsInstallable;
    public bool HasHardwareId => !string.IsNullOrWhiteSpace(HardwareIdText);

    public bool IsSelected
    {
        get => _isSelected;
        set
        {
            if (_isSelected == value) return;
            _isSelected = value;
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(IsSelected)));
        }
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    private static string FormatSize(long bytes)
    {
        if (bytes <= 0) return "";
        if (bytes >= 1024L * 1024 * 1024) return $"{bytes / (1024.0 * 1024 * 1024):0.##} GB";
        if (bytes >= 1024L * 1024) return $"{bytes / (1024.0 * 1024):0.##} MB";
        if (bytes >= 1024) return $"{bytes / 1024.0:0.##} KB";
        return $"{bytes} B";
    }
}
