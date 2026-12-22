using System.Globalization;
using System.Text.Json;
using MeiPcAssistant.Core.Contracts;
using MeiPcAssistant.Core.Enums;
using MeiPcAssistant.Core.Localization;
using MeiPcAssistant.Core.Models;

namespace MeiPcAssistant.Infrastructure.Drivers;

/// <summary>
/// Официальный источник ASUS для материнской платы: GetPDDrivers возвращает ZIP-пакеты ASUS.
/// Пакет не считается установленным автоматически: перед установкой проверяется его INF/CAT.
/// </summary>
public sealed class AsusDriverSource : IDriverSource
{
    private static readonly HashSet<string> DriverCategories = new(StringComparer.OrdinalIgnoreCase)
    {
        "LAN", "Chipset", "Audio", "VGA", "Graphics", "SATA", "RAID", "Storage",
        "Wireless", "WLAN", "Wi-Fi", "Bluetooth", "Card Reader", "USB"
    };

    private readonly HttpClient _http;

    public AsusDriverSource(HttpClient? http = null) => _http = http ?? DriverHttp.Shared;

    public string Id => "asus";
    public string DisplayName => "ASUS";

    public async Task<DriverSourceSearchResult> SearchAsync(DriverSearchContext context, CancellationToken ct = default)
    {
        var board = context.Hardware.Motherboard;
        if (board is null || string.IsNullOrWhiteSpace(board.Product)
            || !board.Manufacturer.Contains("ASUS", StringComparison.OrdinalIgnoreCase))
            return Result(DriverSourceState.Unsupported, LocalizationManager.Instance.Get("Drivers_Source_NoAsusBoard"));

        var build = int.TryParse(context.WindowsBuild, out var b) ? b : 0;
        var osid = build >= 22000 || string.IsNullOrEmpty(context.WindowsBuild) ? "52" : "48";
        var url =
            "https://www.asus.com/support/api/product.asmx/GetPDDrivers" +
            "?website=us&osid=" + osid + "&model=" + Uri.EscapeDataString(board.Product);

        using var request = DriverHttp.CreateRequest(url);
        using var response = await _http.SendAsync(request, ct).ConfigureAwait(false);
        if (!response.IsSuccessStatusCode)
            return Result(DriverSourceState.Error, "ASUS HTTP " + (int)response.StatusCode);

        var json = await response.Content.ReadAsStringAsync(ct).ConfigureAwait(false);
        using var doc = JsonDocument.Parse(json);
        if (!doc.RootElement.TryGetProperty("Result", out var result)
            || !result.TryGetProperty("Obj", out var obj)
            || obj.ValueKind != JsonValueKind.Array)
            return Result(DriverSourceState.NoResults, LocalizationManager.Instance.Get("Drivers_NoUpdatesFound"));

        var candidates = new List<DriverCandidate>();
        foreach (var category in obj.EnumerateArray())
        {
            var categoryName = GetString(category, "Name");
            if (!DriverCategories.Contains(categoryName)) continue;
            if (!category.TryGetProperty("Files", out var files) || files.ValueKind != JsonValueKind.Array) continue;

            JsonElement? file = files.EnumerateArray()
                .Where(f => GetString(f, "DownloadUrl", "Global").Length > 0)
                .Select(f => new { Element = f, Release = GetString(f, "ReleaseDate") })
                .OrderByDescending(x => DriverParsing.TryParseReleaseDate(x.Release, out var d) ? d : DateTime.MinValue)
                .Select(x => (JsonElement?)x.Element)
                .FirstOrDefault();
            if (file is null) continue;
            var fileElement = file.Value;

            var deviceCategory = MapCategory(categoryName, GetString(fileElement, "Title"));
            if (deviceCategory is null) continue;
            var packageTitle = GetString(fileElement, "Title");
            var packageVendor = InferPackageVendor(packageTitle, categoryName);
            var matching = context.Devices
                .Where(d => d.Category == deviceCategory.Value)
                .Where(d => deviceCategory != DeviceCategory.Storage
                            || string.Equals(d.DeviceClass, "SCSIAdapter", StringComparison.OrdinalIgnoreCase)
                            || string.Equals(d.DeviceClass, "HDC", StringComparison.OrdinalIgnoreCase))
                .Where(d => MatchesVendor(d, packageVendor))
                .OrderBy(d => d.Name, StringComparer.InvariantCultureIgnoreCase)
                .ToList();
            if (matching.Count == 0) continue;
            var hardwareIds = matching
                .SelectMany(d => d.HardwareIds)
                .Where(id => !string.IsNullOrWhiteSpace(id))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .Take(8)
                .ToList();
            var target = matching.FirstOrDefault();
            var expectedPublisher = string.IsNullOrWhiteSpace(target?.Manufacturer)
                ? "ASUS"
                : target!.Manufacturer switch
                {
                    var m when m.Contains("Realtek", StringComparison.OrdinalIgnoreCase) => "Realtek",
                    var m when m.Contains("Advanced Micro Devices", StringComparison.OrdinalIgnoreCase)
                               || m.Contains("AMD", StringComparison.OrdinalIgnoreCase) => "AMD",
                    var m when m.Contains("Intel", StringComparison.OrdinalIgnoreCase) => "Intel",
                    var m when m.Contains("MediaTek", StringComparison.OrdinalIgnoreCase) => "MediaTek",
                    var m when m.Contains("ASUS", StringComparison.OrdinalIgnoreCase)
                               || m.Contains("ASUSTeK", StringComparison.OrdinalIgnoreCase) => "ASUS",
                    _ => target!.Manufacturer
                };
            var version = GetString(fileElement, "Version");
            var download = GetString(fileElement, "DownloadUrl", "Global");
            var release = GetString(fileElement, "ReleaseDate");
            var sha = GetString(fileElement, "sha256").ToUpperInvariant();
            var installedChipsetVersion = categoryName.Equals("Chipset", StringComparison.OrdinalIgnoreCase)
                                          && packageVendor.Equals("AMD", StringComparison.OrdinalIgnoreCase)
                ? InstalledDriverSoftware.GetAmdChipsetVersion()
                : null;
            var currentVersion = string.IsNullOrWhiteSpace(installedChipsetVersion)
                ? target?.DriverVersion ?? ""
                : installedChipsetVersion;
            var isUpdateAvailable = DriverParsing.IsVersionNewer(currentVersion, version);
            // Уже установленная версия или пакет старше установленного не показываем
            // как доступное обновление: пользователю нечего устанавливать.
            if (!string.IsNullOrWhiteSpace(currentVersion) && !isUpdateAvailable) continue;

            candidates.Add(new DriverCandidate
            {
                Id = "asus:" + GetString(fileElement, "Id"),
                SourceId = Id,
                SourceName = "ASUS (" + categoryName + ")",
                Title = string.IsNullOrWhiteSpace(packageTitle) ? "ASUS " + categoryName + " " + version : packageTitle,
                DeviceName = target?.Name ?? board.Product,
                DeviceInstanceId = target?.InstanceId ?? "",
                DeviceCategory = deviceCategory.Value.ToString(),
                DeviceManufacturer = target?.Manufacturer ?? "ASUS",
                CurrentVersion = currentVersion,
                AvailableVersion = version,
                ReleaseDate = DriverParsing.TryParseReleaseDate(release, out var releaseDate)
                    ? releaseDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)
                    : null,
                Manufacturer = "ASUS",
                Model = board.Product,
                PackageKind = DriverPackageKind.ZipInf,
                DownloadUrl = download,
                InfoUrl = "https://www.asus.com/support/",
                ExpectedPublisher = expectedPublisher,
                Sha256 = sha.Length == 64 ? sha : null,
                SizeBytes = DriverParsing.ParseSizeBytes(GetString(fileElement, "FileSize")),
                Compatibility = hardwareIds.Count > 0
                    ? DriverCompatibility.NeedsPackageInspection
                    : DriverCompatibility.Unverified,
                CompatibilityReason = hardwareIds.Count > 0
                    ? LocalizationManager.Instance.Get("Drivers_Compat_NeedsPackageInspection")
                    : LocalizationManager.Instance.Get("Drivers_Compat_NoTargetDevice"),
                IsInstallable = hardwareIds.Count > 0,
                IsUpdateAvailable = isUpdateAvailable,
                Notes = LocalizationManager.Instance.Get("Drivers_AsusZipNote"),
                HardwareIds = hardwareIds
            });
        }

        if (candidates.Count == 0)
            return Result(DriverSourceState.NoResults, LocalizationManager.Instance.Get("Drivers_NoUpdatesFound"));

        return new DriverSourceSearchResult
        {
            SourceId = Id,
            SourceName = DisplayName,
            State = DriverSourceState.Ok,
            Message = LocalizationManager.Instance.Format("Drivers_Source_CandidatesFound", candidates.Count),
            Candidates = candidates
        };
    }

    private static DeviceCategory? MapCategory(string category, string title)
    {
        if (category.Equals("LAN", StringComparison.OrdinalIgnoreCase)) return DeviceCategory.Ethernet;
        if (category.Equals("Wireless", StringComparison.OrdinalIgnoreCase)
            || category.Equals("WLAN", StringComparison.OrdinalIgnoreCase)
            || category.Equals("Wi-Fi", StringComparison.OrdinalIgnoreCase))
        {
            if (title.Contains("Bluetooth", StringComparison.OrdinalIgnoreCase)) return DeviceCategory.Bluetooth;
            return DeviceCategory.Wifi;
        }
        if (category.Equals("Bluetooth", StringComparison.OrdinalIgnoreCase)) return DeviceCategory.Bluetooth;
        if (category.Equals("Audio", StringComparison.OrdinalIgnoreCase)) return DeviceCategory.Audio;
        if (category.Equals("Chipset", StringComparison.OrdinalIgnoreCase)) return DeviceCategory.Chipset;
        if (category.Equals("VGA", StringComparison.OrdinalIgnoreCase) || category.Equals("Graphics", StringComparison.OrdinalIgnoreCase))
            return DeviceCategory.Graphics;
        if (category.Equals("SATA", StringComparison.OrdinalIgnoreCase)
            || category.Equals("RAID", StringComparison.OrdinalIgnoreCase)
            || category.Equals("Storage", StringComparison.OrdinalIgnoreCase))
            return DeviceCategory.Storage;
        if (category.Equals("USB", StringComparison.OrdinalIgnoreCase)) return DeviceCategory.Usb;
        return null;
    }

    private static string GetString(JsonElement element, string name)
        => element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String
            ? value.GetString() ?? ""
            : "";

    private static string GetString(JsonElement element, params string[] path)
    {
        var current = element;
        foreach (var part in path)
        {
            if (current.ValueKind != JsonValueKind.Object || !current.TryGetProperty(part, out current))
                return "";
        }
        return current.ValueKind == JsonValueKind.String ? current.GetString() ?? "" : "";
    }

    private static string InferPackageVendor(string title, string categoryName)
    {
        foreach (var vendor in new[] { "Realtek", "AMD", "Intel", "MediaTek", "ASUS" })
            if (title.Contains(vendor, StringComparison.OrdinalIgnoreCase)) return vendor;
        return categoryName.ToUpperInvariant() switch
        {
            "LAN" or "AUDIO" => "Realtek",
            "CHIPSET" => "AMD",
            "SATA" or "RAID" or "STORAGE" => "AMD",
            "VGA" or "GRAPHICS" => "AMD",
            _ => ""
        };
    }

    private static bool MatchesVendor(DeviceInfo device, string vendor)
    {
        if (string.IsNullOrWhiteSpace(vendor)) return true;
        if (device.Manufacturer.Contains(vendor, StringComparison.OrdinalIgnoreCase)) return true;
        return vendor.Equals("AMD", StringComparison.OrdinalIgnoreCase)
                   && device.Manufacturer.Contains("Advanced Micro Devices", StringComparison.OrdinalIgnoreCase)
               || vendor.Equals("ASUS", StringComparison.OrdinalIgnoreCase)
                   && (device.Manufacturer.Contains("ASUSTeK", StringComparison.OrdinalIgnoreCase)
                       || device.Manufacturer.Contains("ASUS", StringComparison.OrdinalIgnoreCase));
    }

    private DriverSourceSearchResult Result(DriverSourceState state, string message) => new()
    {
        SourceId = Id,
        SourceName = DisplayName,
        State = state,
        Message = message
    };
}
