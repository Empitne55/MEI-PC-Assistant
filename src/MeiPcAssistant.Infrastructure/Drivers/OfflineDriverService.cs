using System.Globalization;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Serialization;
using MeiPcAssistant.Core;
using MeiPcAssistant.Core.Contracts;
using MeiPcAssistant.Core.Drivers;
using MeiPcAssistant.Core.Localization;
using MeiPcAssistant.Core.Models;
using Serilog;

namespace MeiPcAssistant.Infrastructure.Drivers;

/// <summary>
/// Работает с локальным каталогом OfflineDrivers: только проверенные пакеты,
/// заранее включённые в установщик. Не скачивает ничего из сети.
/// </summary>
public sealed class OfflineDriverService : IOfflineDriverService
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
        Converters = { new JsonStringEnumConverter() }
    };

    private readonly IDeviceInventoryService _inventory;
    private readonly IDriverCenterService _center;
    private readonly ILogger _logger;
    private readonly string _root;

    public OfflineDriverService(
        IDeviceInventoryService inventory,
        IDriverCenterService center,
        ILogger logger)
        : this(inventory, center, logger, Path.Combine(AppContext.BaseDirectory, "OfflineDrivers"))
    {
    }

    internal OfflineDriverService(
        IDeviceInventoryService inventory,
        IDriverCenterService center,
        ILogger logger,
        string root)
    {
        _inventory = inventory;
        _center = center;
        _logger = logger;
        _root = Path.GetFullPath(root);
    }

    public async Task<OfflineDriverLibraryStatus> GetStatusAsync(CancellationToken ct = default)
    {
        var manifestPath = Path.Combine(_root, "manifest.json");
        if (!File.Exists(manifestPath))
        {
            return new OfflineDriverLibraryStatus
            {
                IsAvailable = false,
                RootPath = _root,
                ManifestPath = manifestPath,
                Error = LocalizationManager.Instance.Get("DriversOffline_ManifestMissing")
            };
        }
        try
        {
            var manifest = await LoadManifestAsync(manifestPath, ct).ConfigureAwait(false);
            var validPackages = manifest.Packages
                .Where(p => !string.IsNullOrWhiteSpace(p.Id) && TryResolvePackagePath(p, out var path) && File.Exists(path))
                .ToList();
            var totalBytes = validPackages
                .Select(p => TryResolvePackagePath(p, out var path) ? new FileInfo(path).Length : 0)
                .Sum();
            return new OfflineDriverLibraryStatus
            {
                IsAvailable = true,
                RootPath = _root,
                ManifestPath = manifestPath,
                PackageCount = validPackages.Count,
                TotalBytes = totalBytes,
                ExclusionCount = manifest.Excluded.Count
            };
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            _logger.Warning(ex, "Не удалось прочитать автономный каталог драйверов");
            return new OfflineDriverLibraryStatus
            {
                IsAvailable = false,
                RootPath = _root,
                ManifestPath = manifestPath,
                Error = LocalizationManager.Instance.Format("DriversOffline_ManifestInvalid", ex.Message)
            };
        }
    }

    public async Task<IReadOnlyList<OfflineDriverMatch>> ScanAsync(CancellationToken ct = default)
    {
        var manifestPath = Path.Combine(_root, "manifest.json");
        if (!File.Exists(manifestPath))
            throw new InvalidOperationException(LocalizationManager.Instance.Get("DriversOffline_ManifestMissing"));
        var manifest = await LoadManifestAsync(manifestPath, ct).ConfigureAwait(false);
        var devices = await _inventory.GetDevicesAsync(ct).ConfigureAwait(false);
        var matches = new List<OfflineDriverMatch>();
        foreach (var device in devices)
        {
            ct.ThrowIfCancellationRequested();
            var (package, matchingId) = FindPackage(device, manifest.Packages);
            var state = DetermineState(device, package);
            if (package is null && !DriverMatcher.IsMissingDriver(device) && !device.IsProblem)
                continue;
            matches.Add(new OfflineDriverMatch
            {
                Device = device,
                Package = package,
                State = state,
                MatchingHardwareId = matchingId,
                IsInstallable = package is not null && state != OfflineDriverState.Current
            });
        }
        return matches
            .OrderByDescending(m => m.IsInstallable)
            .ThenBy(m => StateOrder(m.State))
            .ThenBy(m => m.Device.Name, StringComparer.CurrentCultureIgnoreCase)
            .ToList();
    }

    public async Task<DriverInstallResult> InstallAsync(
        OfflineDriverMatch match,
        IProgress<DriverDownloadProgress>? progress = null,
        CancellationToken ct = default)
    {
        if (match.Package is null || !match.IsInstallable)
            return new DriverInstallResult
            {
                Succeeded = false,
                Error = LocalizationManager.Instance.Get("DriversOffline_NotInstallable")
            };
        var package = match.Package;
        if (!TryResolvePackagePath(package, out var sourcePath) || !File.Exists(sourcePath))
            return new DriverInstallResult
            {
                Succeeded = false,
                Error = LocalizationManager.Instance.Get("DriversOffline_PackageMissing")
            };

        try
        {
            progress?.Report(new DriverDownloadProgress { Stage = LocalizationManager.Instance.Get("DriversOffline_Verifying") });
            var sha = await ComputeSha256Async(sourcePath, ct).ConfigureAwait(false);
            if (!string.IsNullOrWhiteSpace(package.Sha256) &&
                !string.Equals(sha, package.Sha256.Trim(), StringComparison.OrdinalIgnoreCase))
                return new DriverInstallResult
                {
                    Succeeded = false,
                    Error = LocalizationManager.Instance.Get("DriversOffline_HashMismatch")
                };

            var cacheDir = Path.Combine(AppPaths.DataDirectory, "driver-cache", "offline", SafeName(package.Id));
            Directory.CreateDirectory(cacheDir);
            var cachePath = Path.Combine(cacheDir, Path.GetFileName(sourcePath));
            progress?.Report(new DriverDownloadProgress { Stage = LocalizationManager.Instance.Get("DriversOffline_Copying") });
            await CopyFileAsync(sourcePath, cachePath, ct).ConfigureAwait(false);

            var device = match.Device;
            // Передаём помощнику только идентификаторы из пакета. Список всех
            // HardwareIds/CompatibleIds может содержать шаблоны вида *QEMU0002,
            // которые недопустимы для pnputil и отклоняются строгой проверкой helper.
            var deviceIds = device.HardwareIds.Concat(device.CompatibleIds)
                .Where(id => !string.IsNullOrWhiteSpace(id))
                .Select(id => id.Trim())
                .ToHashSet(StringComparer.OrdinalIgnoreCase);
            var ids = package.HardwareIds
                .Where(id => !string.IsNullOrWhiteSpace(id) && deviceIds.Contains(id.Trim()))
                .Select(id => id.Trim())
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .Take(64)
                .ToList();
            if (ids.Count == 0 && !string.IsNullOrWhiteSpace(match.MatchingHardwareId))
                ids.Add(match.MatchingHardwareId.Trim());
            if (ids.Count == 0)
                return new DriverInstallResult
                {
                    Succeeded = false,
                    Error = LocalizationManager.Instance.Get("DriversOffline_NoHardwareId")
                };

            var candidate = new DriverCandidate
            {
                Id = package.Id + ":" + device.InstanceId,
                SourceId = "offline",
                SourceName = LocalizationManager.Instance.Get("DriversOffline_Tab"),
                Title = package.Name,
                DeviceName = device.Name,
                DeviceInstanceId = device.InstanceId,
                DeviceCategory = device.Category.ToString(),
                DeviceManufacturer = device.Manufacturer,
                CurrentVersion = device.DriverVersion,
                AvailableVersion = package.Version,
                Manufacturer = package.Vendor,
                Model = device.Name,
                PackageKind = package.PackageKind,
                InfoUrl = package.SourceUrl,
                ExpectedPublisher = package.ExpectedPublisher,
                Sha256 = sha,
                SizeBytes = new FileInfo(sourcePath).Length,
                Compatibility = DriverCompatibility.ExactHardwareId,
                CompatibilityReason = LocalizationManager.Instance.Get("DriversOffline_MatchedHardwareId"),
                IsInstallable = true,
                IsUpdateAvailable = true,
                Notes = package.Notes,
                HardwareIds = ids
            };
            return await _center.InstallLocalAsync(
                candidate,
                cachePath,
                progress,
                ct,
                (result, token) => VerifyInstalledAsync(match, result, token)).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            _logger.Warning(ex, "Ошибка установки автономного драйвера {Package}", package.Id);
            return new DriverInstallResult { Succeeded = false, Error = ex.Message };
        }
    }

    private async Task<OfflineDriverManifest> LoadManifestAsync(string path, CancellationToken ct)
    {
        await using var stream = File.OpenRead(path);
        var manifest = await JsonSerializer.DeserializeAsync<OfflineDriverManifest>(stream, JsonOptions, ct).ConfigureAwait(false);
        if (manifest is null)
            throw new InvalidDataException("manifest.json is empty");
        if (manifest.SchemaVersion != 1)
            throw new InvalidDataException("Unsupported manifest schema version.");
        return manifest;
    }

    /// <summary>
    /// Проверяет фактическое состояние устройства после установки. Успешный код завершения
    /// установщика сам по себе не подтверждает установку драйвера.
    /// </summary>
    private async Task<DriverInstallResult> VerifyInstalledAsync(
        OfflineDriverMatch match,
        DriverInstallResult result,
        CancellationToken ct)
    {
        var devices = await _inventory.GetDevicesAsync(ct).ConfigureAwait(false);
        var after = devices.FirstOrDefault(d =>
            string.Equals(d.InstanceId, match.Device.InstanceId, StringComparison.OrdinalIgnoreCase));
        var healthy = after is not null
                      && !DriverMatcher.IsMissingDriver(after)
                      && !after.IsProblem;
        var confirmed = healthy
                        && (match.State is OfflineDriverState.Missing or OfflineDriverState.ProblemDevice
                            || !string.Equals(
                                after!.DriverVersion,
                                match.Device.DriverVersion,
                                StringComparison.OrdinalIgnoreCase));
        if (confirmed)
            return result;

        result.Succeeded = false;
        result.Error = LocalizationManager.Instance.Get(
            result.RebootRequired
                ? "DriversOffline_VerifyRebootRequired"
                : "DriversOffline_VerifyFailed");
        return result;
    }

    private bool TryResolvePackagePath(OfflineDriverPackage package, out string path)
    {
        path = "";
        if (string.IsNullOrWhiteSpace(package.FileName) || Path.IsPathRooted(package.FileName)) return false;
        var candidate = Path.GetFullPath(Path.Combine(_root, package.FileName));
        var rootPrefix = _root.TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
        if (!candidate.StartsWith(rootPrefix, StringComparison.OrdinalIgnoreCase)) return false;
        path = candidate;
        return true;
    }

    private static (OfflineDriverPackage? Package, string MatchingId) FindPackage(
        DeviceInfo device,
        IReadOnlyList<OfflineDriverPackage> packages)
    {
        var deviceIds = device.HardwareIds.Concat(device.CompatibleIds)
            .Where(id => !string.IsNullOrWhiteSpace(id))
            .Select(id => id.Trim())
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        OfflineDriverPackage? best = null;
        var matchingId = "";
        foreach (var package in packages)
        {
            var match = package.HardwareIds.FirstOrDefault(id => !string.IsNullOrWhiteSpace(id) && deviceIds.Contains(id.Trim()));
            if (match is null) continue;
            if (best is null || CompareVersions(package.DriverVersion, best.DriverVersion) > 0)
            {
                best = package;
                matchingId = match.Trim();
            }
        }
        return (best, matchingId);
    }

    private static OfflineDriverState DetermineState(DeviceInfo device, OfflineDriverPackage? package)
    {
        if (package is null)
            return DriverMatcher.IsMissingDriver(device) || device.IsProblem
                ? OfflineDriverState.Unmatched
                : OfflineDriverState.Current;
        if (DriverMatcher.IsMissingDriver(device)) return OfflineDriverState.Missing;
        if (device.IsProblem) return OfflineDriverState.ProblemDevice;
        if (package.DriverVersions.Count > 0 &&
            package.DriverVersions.Any(v => !string.IsNullOrWhiteSpace(v) &&
                                            string.Equals(v.Trim(), device.DriverVersion?.Trim(), StringComparison.OrdinalIgnoreCase)))
            return OfflineDriverState.Current;
        if (!string.IsNullOrWhiteSpace(package.DriverVersion) && IsNewer(package.DriverVersion, device.DriverVersion))
            return OfflineDriverState.UpdateAvailable;
        return OfflineDriverState.Current;
    }

    private static int StateOrder(OfflineDriverState state) => state switch
    {
        OfflineDriverState.Missing => 0,
        OfflineDriverState.ProblemDevice => 1,
        OfflineDriverState.UpdateAvailable => 2,
        OfflineDriverState.Current => 3,
        _ => 4
    };

    private static bool IsNewer(string available, string current)
    {
        if (string.IsNullOrWhiteSpace(current)) return true;
        return CompareVersions(available, current) > 0;
    }

    private static int CompareVersions(string? left, string? right)
    {
        var a = ParseVersion(left);
        var b = ParseVersion(right);
        for (var i = 0; i < Math.Max(a.Count, b.Count); i++)
        {
            var av = i < a.Count ? a[i] : 0;
            var bv = i < b.Count ? b[i] : 0;
            if (av != bv) return av.CompareTo(bv);
        }
        return 0;
    }

    private static IReadOnlyList<long> ParseVersion(string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return Array.Empty<long>();
        var parts = value.Split('.', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        var result = new List<long>();
        foreach (var part in parts)
        {
            var digits = new string(part.TakeWhile(char.IsDigit).ToArray());
            if (!long.TryParse(digits, NumberStyles.None, CultureInfo.InvariantCulture, out var number)) break;
            result.Add(number);
        }
        return result;
    }

    private static async Task<string> ComputeSha256Async(string path, CancellationToken ct)
    {
        await using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read, 81920, useAsync: true);
        var hash = await SHA256.HashDataAsync(stream, ct).ConfigureAwait(false);
        return Convert.ToHexString(hash);
    }

    private static async Task CopyFileAsync(string source, string destination, CancellationToken ct)
    {
        await using var input = new FileStream(source, FileMode.Open, FileAccess.Read, FileShare.Read, 81920, useAsync: true);
        await using var output = new FileStream(destination, FileMode.Create, FileAccess.Write, FileShare.None, 81920, useAsync: true);
        await input.CopyToAsync(output, ct).ConfigureAwait(false);
    }

    private static string SafeName(string value)
    {
        var chars = value.Select(c => char.IsLetterOrDigit(c) || c is '-' or '_' ? c : '_').ToArray();
        return new string(chars);
    }
}
