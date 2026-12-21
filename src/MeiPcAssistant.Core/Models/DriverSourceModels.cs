using System;
using System.Collections.Generic;

namespace MeiPcAssistant.Core.Models;

public enum DriverPackageKind
{
    WindowsUpdate,
    Executable,
    Msi,
    ZipInf,
    Inf
}

public enum DriverCompatibility
{
    ExactHardwareId,
    ConfirmedByVendor,
    NeedsPackageInspection,
    Unverified,
    Incompatible,
    Blocked
}

public enum DriverSourceState
{
    Ok,
    NoResults,
    Unsupported,
    Error
}

/// <summary>Единый кандидат драйвера из любого официального источника.</summary>
public sealed class DriverCandidate
{
    public string Id { get; init; } = "";
    public string SourceId { get; init; } = "";
    public string SourceName { get; init; } = "";
    public string Title { get; init; } = "";
    public string DeviceName { get; init; } = "";
    public string DeviceInstanceId { get; init; } = "";
    public string DeviceCategory { get; init; } = "";
    public string DeviceManufacturer { get; init; } = "";
    public string CurrentVersion { get; init; } = "";
    public string AvailableVersion { get; init; } = "";
    public string? ReleaseDate { get; init; }
    public string? Manufacturer { get; init; }
    public string? Model { get; init; }
    public DriverPackageKind PackageKind { get; init; }
    public string? DownloadUrl { get; init; }
    public string? InfoUrl { get; init; }
    public string? UpdateId { get; init; }
    public string ExpectedPublisher { get; init; } = "";
    public string? Sha256 { get; init; }
    public long SizeBytes { get; init; }
    public DriverCompatibility Compatibility { get; init; } = DriverCompatibility.Unverified;
    public string CompatibilityReason { get; init; } = "";
    public bool IsInstallable { get; init; }
    public bool IsUpdateAvailable { get; init; } = true;
    public string Notes { get; init; } = "";
    public IReadOnlyList<string> HardwareIds { get; init; } = Array.Empty<string>();
}

public sealed class DriverSourceSearchResult
{
    public string SourceId { get; init; } = "";
    public string SourceName { get; init; } = "";
    public DriverSourceState State { get; init; }
    public string Message { get; init; } = "";
    public IReadOnlyList<DriverCandidate> Candidates { get; init; } = Array.Empty<DriverCandidate>();
}

public sealed class DriverSearchContext
{
    public HardwareInfo Hardware { get; init; } = new();
    public IReadOnlyList<DeviceInfo> Devices { get; init; } = Array.Empty<DeviceInfo>();
    public string WindowsVersion { get; init; } = "";
    public string WindowsBuild { get; init; } = "";
}

public sealed class DriverSearchResult
{
    public DateTimeOffset CheckedAt { get; init; } = DateTimeOffset.Now;
    public IReadOnlyList<DriverCandidate> Candidates { get; init; } = Array.Empty<DriverCandidate>();
    public IReadOnlyList<DriverSourceSearchResult> Sources { get; init; } = Array.Empty<DriverSourceSearchResult>();
    public int FailedSourceCount => Sources.Count(s => s.State == DriverSourceState.Error);
}

public sealed class DriverDownloadProgress
{
    public string Stage { get; init; } = "";
    public long BytesReceived { get; init; }
    public long? TotalBytes { get; init; }
    public double? Percent => TotalBytes is > 0 ? Math.Clamp(BytesReceived * 100.0 / TotalBytes.Value, 0, 100) : null;
}

public sealed class DriverDownloadResult
{
    public bool Success { get; init; }
    public bool Canceled { get; init; }
    public string Error { get; init; } = "";
    public string FilePath { get; init; } = "";
    public string Sha256 { get; init; } = "";
    public string SignatureStatus { get; init; } = "";
    public string SignerSubject { get; init; } = "";
    public string PublisherStatus { get; init; } = "";
    public bool PackageInspected { get; init; }
    public string PackageNote { get; init; } = "";
}

public sealed class DriverOperationRecord
{
    public long Id { get; set; }
    public DateTimeOffset Timestamp { get; set; } = DateTimeOffset.Now;
    public string DeviceName { get; set; } = "";
    public string DeviceInstanceId { get; set; } = "";
    public string Manufacturer { get; set; } = "";
    public string OldVersion { get; set; } = "";
    public string NewVersion { get; set; } = "";
    public string SourceId { get; set; } = "";
    public string PackageTitle { get; set; } = "";
    public string SourceUrl { get; set; } = "";
    public string PackageSha256 { get; set; } = "";
    public string SignatureStatus { get; set; } = "";
    public string SignerPublisher { get; set; } = "";
    public string CompatibilityResult { get; set; } = "";
    public string DownloadResult { get; set; } = "";
    public string InstallResult { get; set; } = "";
    public int ExitCode { get; set; }
    public bool RebootRequired { get; set; }
    public string Error { get; set; } = "";
    public string ReportPath { get; set; } = "";
}
