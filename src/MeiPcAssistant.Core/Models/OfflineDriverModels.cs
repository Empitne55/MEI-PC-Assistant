namespace MeiPcAssistant.Core.Models;

public enum OfflineDriverState
{
    Missing,
    UpdateAvailable,
    Current,
    ProblemDevice,
    Unmatched
}

/// <summary>Описание одного драйверного пакета, физически входящего в автономный набор.</summary>
public sealed class OfflineDriverPackage
{
    public string Id { get; init; } = "";
    public string Name { get; init; } = "";
    public string Vendor { get; init; } = "";
    public string Version { get; init; } = "";
    /// <summary>Версия драйвера в формате Windows (например, 100.85.0.0). Может быть пустой.</summary>
    public string DriverVersion { get; init; } = "";
    /// <summary>
    /// Все версии драйверов, встречающиеся в INF-файлах пакета. Нужны для составных
    /// ZIP-пакетов (например, VirtIO), где разные устройства имеют разные версии INF.
    /// </summary>
    public IReadOnlyList<string> DriverVersions { get; init; } = Array.Empty<string>();
    public string Category { get; init; } = "";
    public DriverPackageKind PackageKind { get; init; } = DriverPackageKind.ZipInf;
    public string FileName { get; init; } = "";
    public long SizeBytes { get; init; }
    public string Sha256 { get; init; } = "";
    public string ExpectedPublisher { get; init; } = "";
    public IReadOnlyList<string> HardwareIds { get; init; } = Array.Empty<string>();
    public IReadOnlyList<string> DeviceCategories { get; init; } = Array.Empty<string>();
    public string License { get; init; } = "";
    public string LicenseUrl { get; init; } = "";
    public string SourceUrl { get; init; } = "";
    public string Notes { get; init; } = "";
}

public sealed class OfflineDriverExclusion
{
    public string Vendor { get; init; } = "";
    public string Package { get; init; } = "";
    public string Reason { get; init; } = "";
    public string LicenseUrl { get; init; } = "";
    public string SourceUrl { get; init; } = "";
}

/// <summary>Автономный каталог. Хранится в OfflineDrivers\manifest.json.</summary>
public sealed class OfflineDriverManifest
{
    public int SchemaVersion { get; init; } = 1;
    public DateTimeOffset GeneratedAt { get; init; }
    public string Description { get; init; } = "";
    public IReadOnlyList<OfflineDriverPackage> Packages { get; init; } = Array.Empty<OfflineDriverPackage>();
    public IReadOnlyList<OfflineDriverExclusion> Excluded { get; init; } = Array.Empty<OfflineDriverExclusion>();
}

public sealed class OfflineDriverLibraryStatus
{
    public bool IsAvailable { get; init; }
    public string RootPath { get; init; } = "";
    public string ManifestPath { get; init; } = "";
    public int PackageCount { get; init; }
    public long TotalBytes { get; init; }
    public int ExclusionCount { get; init; }
    public string Error { get; init; } = "";
}

/// <summary>Сопоставление устройства с пакетом автономного набора.</summary>
public sealed class OfflineDriverMatch
{
    public DeviceInfo Device { get; init; } = new();
    public OfflineDriverPackage? Package { get; init; }
    public OfflineDriverState State { get; init; }
    public string MatchingHardwareId { get; init; } = "";
    public bool IsInstallable { get; init; }
}
