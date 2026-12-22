using System.ComponentModel;
using MeiPcAssistant.Core.Enums;
using MeiPcAssistant.Core.Localization;
using MeiPcAssistant.Core.Models;

namespace MeiPcAssistant.App.ViewModels;

/// <summary>Отображаемый кандидат драйвера из объединённого центра драйверов.</summary>
public sealed class DriverCandidateItemViewModel : INotifyPropertyChanged
{
    private bool _isQueued;
    private bool _isSelected;

    public DriverCandidateItemViewModel(DriverCandidate candidate, bool isQueued = false)
    {
        Candidate = candidate;
        _isQueued = isQueued;
        var L = LocalizationManager.Instance;
        Title = string.IsNullOrWhiteSpace(candidate.Title) ? "—" : candidate.Title;
        SourceName = string.IsNullOrWhiteSpace(candidate.SourceName) ? candidate.SourceId : candidate.SourceName;

        if (Enum.TryParse<DeviceCategory>(candidate.DeviceCategory, true, out var category))
            CategoryText = L.Get("DeviceCategory_" + category);
        else
            CategoryText = string.IsNullOrWhiteSpace(candidate.DeviceCategory) ? "—" : candidate.DeviceCategory;

        CompatibilityText = candidate.Compatibility switch
        {
            DriverCompatibility.ExactHardwareId => L.Get("Drivers_Compat_ExactHardwareId"),
            DriverCompatibility.ConfirmedByVendor => L.Get("Drivers_Compat_VendorConfirmed"),
            DriverCompatibility.NeedsPackageInspection => L.Get("Drivers_Compat_NeedsPackageInspection"),
            DriverCompatibility.Incompatible => L.Get("Drivers_Compat_Incompatible"),
            DriverCompatibility.Blocked => L.Get("Drivers_Compat_Blocked"),
            _ => L.Get("Drivers_Compat_Unverified")
        };
        var compatibilityReason = candidate.CompatibilityReason?.Trim() ?? "";
        if (string.Equals(compatibilityReason, CompatibilityText, StringComparison.OrdinalIgnoreCase))
            compatibilityReason = "";
        CompatibilityReason = compatibilityReason;

        var current = string.IsNullOrWhiteSpace(candidate.CurrentVersion) ? L.Get("Drivers_UnknownValue") : candidate.CurrentVersion;
        var available = string.IsNullOrWhiteSpace(candidate.AvailableVersion) ? L.Get("Drivers_UnknownValue") : candidate.AvailableVersion;
        VersionText = L.Format("Drivers_VersionFormat", current, available);

        var parts = new List<string> { CategoryText };
        if (!string.IsNullOrWhiteSpace(candidate.Manufacturer)) parts.Add(candidate.Manufacturer);
        if (!string.IsNullOrWhiteSpace(candidate.Model)) parts.Add(candidate.Model);
        if (candidate.SizeBytes > 0) parts.Add(FormatSize(candidate.SizeBytes));
        if (!string.IsNullOrWhiteSpace(candidate.ReleaseDate)) parts.Add(candidate.ReleaseDate);
        DetailsText = string.Join(" · ", parts);
        HardwareIdText = candidate.HardwareIds.Count > 0 ? string.Join("; ", candidate.HardwareIds.Take(4)) : "";
        var notes = candidate.Notes?.Trim() ?? "";
        if (string.Equals(notes, CompatibilityText, StringComparison.OrdinalIgnoreCase)
            || string.Equals(notes, CompatibilityReason, StringComparison.OrdinalIgnoreCase))
            notes = "";
        Notes = notes;
        InfoUrl = candidate.InfoUrl ?? candidate.DownloadUrl;
    }

    public DriverCandidate Candidate { get; }
    public string Title { get; }
    public string SourceName { get; }
    public string CategoryText { get; }
    public string CompatibilityText { get; }
    public string CompatibilityReason { get; }
    public string VersionText { get; }
    public string DetailsText { get; }
    public string HardwareIdText { get; }
    public string Notes { get; }
    public string? InfoUrl { get; }
    public string SourceButtonText => LocalizationManager.Instance.Get("Drivers_OpenSource");
    public bool HasHardwareId => !string.IsNullOrWhiteSpace(HardwareIdText);
    public bool HasCompatibilityReason => !string.IsNullOrWhiteSpace(CompatibilityReason);
    public bool HasNotes => !string.IsNullOrWhiteSpace(Notes);
    public bool HasInfoUrl => !string.IsNullOrWhiteSpace(InfoUrl);
    public bool CanInstall => Candidate.IsInstallable
        && (Candidate.PackageKind != DriverPackageKind.WindowsUpdate || !string.IsNullOrWhiteSpace(Candidate.UpdateId));
    public bool CanBatchUpdate => CanInstall && Candidate.IsUpdateAvailable;
    public string SearchText => $"{Title} {SourceName} {CategoryText} {Candidate.DeviceName} {Candidate.Manufacturer} {Candidate.Model} {Candidate.AvailableVersion}";

    public bool IsQueued
    {
        get => _isQueued;
        set
        {
            if (_isQueued == value) return;
            _isQueued = value;
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(IsQueued)));
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(QueueActionText)));
        }
    }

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

    public string QueueActionText
    {
        get
        {
            var L = LocalizationManager.Instance;
            return _isQueued ? L.Get("Drivers_QueueRemove") : L.Get("Drivers_QueueAdd");
        }
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    private static string FormatSize(long bytes)
    {
        if (bytes >= 1024L * 1024 * 1024) return $"{bytes / (1024.0 * 1024 * 1024):0.##} GB";
        if (bytes >= 1024L * 1024) return $"{bytes / (1024.0 * 1024):0.##} MB";
        if (bytes >= 1024) return $"{bytes / 1024.0:0.##} KB";
        return $"{bytes} B";
    }
}

/// <summary>Строка истории операций с драйверами.</summary>
public sealed class DriverHistoryItemViewModel
{
    public DriverHistoryItemViewModel(DriverOperationRecord record)
    {
        TimeText = record.Timestamp.LocalDateTime.ToString("g");
        Title = string.IsNullOrWhiteSpace(record.PackageTitle) ? "—" : record.PackageTitle;
        DeviceName = record.DeviceName;
        SourceName = record.SourceId;
        ResultText = string.IsNullOrWhiteSpace(record.InstallResult)
            ? record.Error
            : record.InstallResult;
        ErrorText = record.Error;
    }

    public string TimeText { get; }
    public string Title { get; }
    public string DeviceName { get; }
    public string SourceName { get; }
    public string ResultText { get; }
    public string ErrorText { get; }
    public string Summary => $"{TimeText} · {Title} · {ResultText}";
    public bool HasError => !string.IsNullOrWhiteSpace(ErrorText);
}
