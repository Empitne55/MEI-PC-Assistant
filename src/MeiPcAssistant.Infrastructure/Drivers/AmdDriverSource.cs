using System.Globalization;
using System.Text.RegularExpressions;
using MeiPcAssistant.Core.Contracts;
using MeiPcAssistant.Core.Localization;
using MeiPcAssistant.Core.Models;

namespace MeiPcAssistant.Infrastructure.Drivers;

/// <summary>
/// Официальный источник AMD: страницы поддержки чипсетов и видеокарт AMD содержат прямые ссылки
/// на официальные установщики. Выбор пакета ограничен поддерживаемыми моделями и https-хостом AMD.
/// </summary>
public sealed class AmdDriverSource : IDriverSource
{
    private static readonly string[] Chipsets =
    {
        "X870E", "X870", "B850", "B840", "X670E", "X670", "B650E", "B650", "A620",
        "X570", "B550", "A520", "X470", "B450", "A320"
    };

    private static readonly Dictionary<string, string> SocketByChipset = new(StringComparer.OrdinalIgnoreCase)
    {
        ["X870E"] = "am5", ["X870"] = "am5", ["B850"] = "am5", ["B840"] = "am5",
        ["X670E"] = "am5", ["X670"] = "am5", ["B650E"] = "am5", ["B650"] = "am5", ["A620"] = "am5",
        ["X570"] = "am4", ["B550"] = "am4", ["A520"] = "am4", ["X470"] = "am4", ["B450"] = "am4", ["A320"] = "am4"
    };

    private readonly HttpClient _http;

    public AmdDriverSource(HttpClient? http = null) => _http = http ?? DriverHttp.Shared;

    public string Id => "amd";
    public string DisplayName => "AMD";

    public async Task<DriverSourceSearchResult> SearchAsync(DriverSearchContext context, CancellationToken ct = default)
    {
        var candidates = new List<DriverCandidate>();
        var errors = new List<string>();
        var motherboard = context.Hardware.Motherboard;
        var boardText = $"{motherboard?.Manufacturer} {motherboard?.Product}".Trim();
        var chipsetDevice = context.Devices.Any(d =>
            d.Category == Core.Enums.DeviceCategory.Chipset
            && (d.Manufacturer.Contains("AMD", StringComparison.OrdinalIgnoreCase)
                || d.Manufacturer.Contains("Advanced Micro Devices", StringComparison.OrdinalIgnoreCase)));
        var boardNamesChipset = motherboard is not null
            && Chipsets.Any(c => motherboard.Product.Contains(c, StringComparison.OrdinalIgnoreCase));
        var isAmdBoard = boardText.Contains("AMD", StringComparison.OrdinalIgnoreCase)
                         || chipsetDevice
                         || boardNamesChipset;
        var gpu = context.Hardware.Gpus.FirstOrDefault(g =>
            g.Manufacturer.Contains("AMD", StringComparison.OrdinalIgnoreCase)
            || g.Name.Contains("Radeon", StringComparison.OrdinalIgnoreCase));

        if (isAmdBoard && motherboard is not null)
        {
            var chipset = Chipsets.FirstOrDefault(c =>
                motherboard.Product.Contains(c, StringComparison.OrdinalIgnoreCase));
            if (chipset is not null)
            {
                try
                {
                    var url = $"https://www.amd.com/en/support/downloads/drivers.html/chipsets/{SocketByChipset[chipset]}/{chipset.ToLowerInvariant()}.html";
                    var html = await GetStringAsync(url, ct).ConfigureAwait(false);
                    var match = Regex.Match(html, @"https://drivers\.amd\.com/drivers/amd_chipset_software_([0-9.]+)\.exe", RegexOptions.IgnoreCase);
                    if (match.Success)
                    {
                        var version = match.Groups[1].Value;
                        var installedVersion = InstalledDriverSoftware.GetAmdChipsetVersion();
                        var isUpdateAvailable = DriverParsing.IsVersionNewer(installedVersion, version);
                        var targetDevice = context.Devices.FirstOrDefault(d =>
                            d.Category == Core.Enums.DeviceCategory.Chipset
                            && (d.Manufacturer.Contains("AMD", StringComparison.OrdinalIgnoreCase)
                                || d.Manufacturer.Contains("Advanced Micro Devices", StringComparison.OrdinalIgnoreCase)))
                            ?? context.Devices.FirstOrDefault(d => d.Category == Core.Enums.DeviceCategory.Chipset);
                        if (!isUpdateAvailable) goto GpuCandidates;
                        candidates.Add(new DriverCandidate
                        {
                            Id = "amd:chipset:" + version,
                            SourceId = Id,
                            SourceName = DisplayName,
                            Title = "AMD Chipset Software " + version,
                            DeviceName = targetDevice?.Name ?? boardText,
                            DeviceInstanceId = targetDevice?.InstanceId ?? "",
                            DeviceCategory = "Chipset",
                            DeviceManufacturer = targetDevice?.Manufacturer ?? "AMD",
                            CurrentVersion = installedVersion ?? "",
                            AvailableVersion = version,
                            Manufacturer = "AMD",
                            Model = chipset,
                            PackageKind = DriverPackageKind.Executable,
                            DownloadUrl = match.Value,
                            InfoUrl = url,
                            ExpectedPublisher = "Advanced Micro Devices",
                            SizeBytes = 0,
                            Compatibility = DriverCompatibility.ConfirmedByVendor,
                            CompatibilityReason = LocalizationManager.Instance.Get("Drivers_Compat_VendorConfirmed"),
                            IsInstallable = true,
                            Notes = string.IsNullOrWhiteSpace(installedVersion)
                                ? LocalizationManager.Instance.Get("Drivers_CurrentVersionUnknown")
                                : LocalizationManager.Instance.Format("Drivers_CurrentVersionNote", installedVersion, version),
                            IsUpdateAvailable = isUpdateAvailable,
                            HardwareIds = targetDevice?.HardwareIds ?? Array.Empty<string>()
                        });
                    }
                    else
                    {
                        errors.Add(LocalizationManager.Instance.Get("Drivers_Source_NoPackageOnPage"));
                    }
                }
                catch (Exception ex) when (ex is not OperationCanceledException)
                {
                    errors.Add(ex.Message);
                }
            }
        }

GpuCandidates:
        if (gpu is not null)
        {
            try
            {
                const string url = "https://www.amd.com/en/support/download/drivers.html";
                var html = await GetStringAsync(url, ct).ConfigureAwait(false);
                var matches = Regex.Matches(html, @"https://drivers\.amd\.com/drivers/installer/[^""'\s<>]+\.exe", RegexOptions.IgnoreCase);
                var link = matches.Select(m => m.Value)
                    .FirstOrDefault(v => v.Contains("amd-software-adrenalin-edition", StringComparison.OrdinalIgnoreCase));
                if (link is not null)
                {
                    var fileName = link[(link.LastIndexOf('/') + 1)..];
                    var versionMatch = Regex.Match(fileName, @"adrenalin-edition-([0-9][0-9A-Za-z.]*)", RegexOptions.IgnoreCase);
                    var version = versionMatch.Success ? versionMatch.Groups[1].Value : "latest";
                    candidates.Add(new DriverCandidate
                    {
                        Id = "amd:gpu:" + version,
                        SourceId = Id,
                        SourceName = DisplayName,
                        Title = "AMD Software: Adrenalin Edition " + version,
                        DeviceName = gpu.Name,
                        DeviceInstanceId = gpu.PnpDeviceId,
                        DeviceCategory = "Graphics",
                        DeviceManufacturer = gpu.Manufacturer,
                        CurrentVersion = gpu.DriverVersion,
                        AvailableVersion = version,
                        Manufacturer = "AMD",
                        Model = DriverParsing.NormalizeGpuName(gpu.Name),
                        PackageKind = DriverPackageKind.Executable,
                        DownloadUrl = link,
                        InfoUrl = url,
                        ExpectedPublisher = "Advanced Micro Devices",
                        Compatibility = DriverCompatibility.ConfirmedByVendor,
                        CompatibilityReason = LocalizationManager.Instance.Get("Drivers_Compat_VendorConfirmed"),
                        IsInstallable = true,
                        Notes = LocalizationManager.Instance.Get("Drivers_CurrentVersionUnknown"),
                        HardwareIds = Array.Empty<string>()
                    });
                }
                else
                {
                    errors.Add(LocalizationManager.Instance.Get("Drivers_Source_NoPackageOnPage"));
                }
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                errors.Add(ex.Message);
            }
        }

        if (candidates.Count == 0)
        {
            if (!isAmdBoard && gpu is null)
                return Result(DriverSourceState.Unsupported, LocalizationManager.Instance.Get("Drivers_Source_NoAmdHardware"));
            return Result(errors.Count > 0 ? DriverSourceState.Error : DriverSourceState.NoResults,
                errors.Count > 0 ? string.Join("; ", errors.Distinct()) : LocalizationManager.Instance.Get("Drivers_NoUpdatesFound"));
        }

        return new DriverSourceSearchResult
        {
            SourceId = Id,
            SourceName = DisplayName,
            State = DriverSourceState.Ok,
            Message = LocalizationManager.Instance.Format("Drivers_Source_CandidatesFound", candidates.Count),
            Candidates = candidates
        };
    }

    private async Task<string> GetStringAsync(string url, CancellationToken ct)
    {
        using var request = DriverHttp.CreateRequest(url);
        using var response = await _http.SendAsync(request, ct).ConfigureAwait(false);
        response.EnsureSuccessStatusCode();
        return await response.Content.ReadAsStringAsync(ct).ConfigureAwait(false);
    }

    private DriverSourceSearchResult Result(DriverSourceState state, string message) => new()
    {
        SourceId = Id,
        SourceName = DisplayName,
        State = state,
        Message = message
    };
}
