using System.Diagnostics;
using System.Globalization;
using System.Text.Json;
using System.Xml.Linq;
using MeiPcAssistant.Core.Contracts;
using MeiPcAssistant.Core.Localization;
using MeiPcAssistant.Core.Models;

namespace MeiPcAssistant.Infrastructure.Drivers;

/// <summary>
/// Официальный источник NVIDIA: список продуктов из lookupValueSearch и последний WHQL DCH-драйвер
/// из AjaxDriverService. Совпадение подтверждается списком поддерживаемых продуктов NVIDIA.
/// </summary>
public sealed class NvidiaDriverSource : IDriverSource
{
    private const string ProductLookupUrl =
        "https://www.nvidia.com/Download/API/lookupValueSearch.aspx?TypeID=3";

    private readonly HttpClient _http;

    public NvidiaDriverSource(HttpClient? http = null) => _http = http ?? DriverHttp.Shared;

    public string Id => "nvidia";
    public string DisplayName => "NVIDIA";

    public async Task<DriverSourceSearchResult> SearchAsync(DriverSearchContext context, CancellationToken ct = default)
    {
        var gpu = context.Hardware.Gpus.FirstOrDefault(g =>
            g.Manufacturer.Contains("NVIDIA", StringComparison.OrdinalIgnoreCase)
            || g.Name.Contains("NVIDIA", StringComparison.OrdinalIgnoreCase)
            || g.Name.Contains("GeForce", StringComparison.OrdinalIgnoreCase)
            || g.Name.Contains("Quadro", StringComparison.OrdinalIgnoreCase));
        if (gpu is null)
            return NoResult(DriverSourceState.Unsupported, LocalizationManager.Instance.Get("Drivers_Source_NoNvidiaGpu"));

        var productName = await FindProductNameAsync(gpu.Name, ct).ConfigureAwait(false);
        if (productName is null)
            return NoResult(DriverSourceState.Unsupported, LocalizationManager.Instance.Get("Drivers_Source_ProductNotMatched"));

        JsonElement downloadInfo = default;
        var found = false;
        foreach (var psid in new[] { "120", "129", "128" })
        {
            var url =
                "https://gfwsl.geforce.com/services_toolkit/services/com/nvidia/services/AjaxDriverService.php" +
                "?func=DriverManualLookup&psid=" + psid +
                "&pfid=" + Uri.EscapeDataString(productName.Value.Value) +
                "&osID=57&languageCode=1033&isWHQL=1&dch=1&sort1=0&numberOfResults=1";
            using var response = await _http.GetAsync(url, ct).ConfigureAwait(false);
            if (!response.IsSuccessStatusCode) continue;
            var json = await response.Content.ReadAsStringAsync(ct).ConfigureAwait(false);
            using var doc = JsonDocument.Parse(json);
            var root = doc.RootElement;
            if (!root.TryGetProperty("Success", out var success) || success.GetString() != "1") continue;
            if (!root.TryGetProperty("IDS", out var ids) || ids.GetArrayLength() == 0) continue;
            if (!ids[0].TryGetProperty("downloadInfo", out var info)) continue;
            if (!info.TryGetProperty("Success", out var ds) || ds.GetString() != "1") continue;
            downloadInfo = info.Clone();
            found = true;
            break;
        }

        if (!found)
            return NoResult(DriverSourceState.NoResults, LocalizationManager.Instance.Get("Drivers_NoUpdatesFound"));

        var version = GetString(downloadInfo, "Version");
        var downloadUrl = GetString(downloadInfo, "DownloadURL");
        if (string.IsNullOrWhiteSpace(version) || string.IsNullOrWhiteSpace(downloadUrl))
            return NoResult(DriverSourceState.NoResults, LocalizationManager.Instance.Get("Drivers_NoUpdatesFound"));

        var supported = IsProductSupported(downloadInfo, productName.Value.Name);
        if (!supported)
            return NoResult(DriverSourceState.NoResults, LocalizationManager.Instance.Get("Drivers_Source_ProductNotSupported"));

        var installed = await GetInstalledMarketingVersionAsync(ct).ConfigureAwait(false);
        var isUpdate = installed is null
            ? true
            : DriverParsing.IsVersionNewer(installed, version);
        var sizeBytes = DriverParsing.ParseSizeBytes(GetString(downloadInfo, "DownloadURLFileSize"));
        var releaseRaw = GetString(downloadInfo, "ReleaseDateTime");
        var release = DriverParsing.TryParseReleaseDate(releaseRaw, out var releaseDate)
            ? releaseDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)
            : null;

        var candidate = new DriverCandidate
        {
            Id = "nvidia:" + version,
            SourceId = Id,
            SourceName = DisplayName,
            Title = "NVIDIA " + productName.Value.Name + " " + version,
            DeviceName = gpu.Name,
            DeviceInstanceId = gpu.PnpDeviceId,
            DeviceCategory = "Graphics",
            DeviceManufacturer = gpu.Manufacturer,
            CurrentVersion = installed ?? gpu.DriverVersion,
            AvailableVersion = version,
            ReleaseDate = release,
            Manufacturer = "NVIDIA",
            Model = productName.Value.Name,
            PackageKind = DriverPackageKind.Executable,
            DownloadUrl = downloadUrl,
            InfoUrl = GetString(downloadInfo, "DetailsURL"),
            ExpectedPublisher = "NVIDIA",
            SizeBytes = sizeBytes,
            Compatibility = DriverCompatibility.ConfirmedByVendor,
            CompatibilityReason = LocalizationManager.Instance.Get("Drivers_Compat_VendorConfirmed"),
            IsInstallable = isUpdate,
            IsUpdateAvailable = isUpdate,
            Notes = installed is null
                ? LocalizationManager.Instance.Get("Drivers_CurrentVersionUnknown")
                : LocalizationManager.Instance.Format("Drivers_CurrentVersionNote", installed, version),
            HardwareIds = Array.Empty<string>()
        };

        return new DriverSourceSearchResult
        {
            SourceId = Id,
            SourceName = DisplayName,
            State = DriverSourceState.Ok,
            Message = isUpdate
                ? LocalizationManager.Instance.Format("Drivers_Source_CandidateFound", version)
                : LocalizationManager.Instance.Format("Drivers_Source_UpToDate", installed ?? "?"),
            Candidates = new[] { candidate }
        };
    }

    private async Task<(string Name, string Value)?> FindProductNameAsync(string gpuName, CancellationToken ct)
    {
        using var request = DriverHttp.CreateRequest(ProductLookupUrl);
        using var response = await _http.SendAsync(request, ct).ConfigureAwait(false);
        if (!response.IsSuccessStatusCode) return null;
        var xml = await response.Content.ReadAsStringAsync(ct).ConfigureAwait(false);
        var doc = XDocument.Parse(xml);
        var target = DriverParsing.NormalizeGpuName(gpuName);
        var products = doc.Descendants("LookupValue")
            .Select(e => (Name: e.Element("Name")?.Value ?? "", Value: e.Element("Value")?.Value ?? ""))
            .Where(p => p.Value.Length > 0)
            .Select(p => (Name: DriverParsing.NormalizeGpuName(p.Name), p.Value))
            .ToList();

        var exact = products.FirstOrDefault(p => string.Equals(p.Name, target, StringComparison.OrdinalIgnoreCase));
        if (exact.Name is not null) return exact;
        var starts = products
            .Where(p => target.StartsWith(p.Name, StringComparison.OrdinalIgnoreCase)
                        || p.Name.StartsWith(target, StringComparison.OrdinalIgnoreCase))
            .OrderByDescending(p => p.Name.Length)
            .FirstOrDefault();
        return starts.Name is null ? null : starts;
    }

    private static bool IsProductSupported(JsonElement downloadInfo, string productName)
    {
        if (!downloadInfo.TryGetProperty("series", out var series)) return true;
        foreach (var s in series.EnumerateArray())
        {
            if (!s.TryGetProperty("products", out var products)) continue;
            foreach (var p in products.EnumerateArray())
            {
                var raw = GetString(p, "productName");
                var name = DriverParsing.NormalizeGpuName(Uri.UnescapeDataString(raw));
                if (string.Equals(name, productName, StringComparison.OrdinalIgnoreCase))
                    return true;
            }
        }
        return false;
    }

    private static string GetString(JsonElement element, string name)
        => element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String
            ? value.GetString() ?? ""
            : "";

    private static async Task<string?> GetInstalledMarketingVersionAsync(CancellationToken ct)
    {
        try
        {
            var psi = new ProcessStartInfo
            {
                FileName = "nvidia-smi.exe",
                Arguments = "--query-gpu=driver_version --format=csv,noheader",
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false,
                CreateNoWindow = true
            };
            using var process = Process.Start(psi);
            if (process is null) return null;
            var readTask = process.StandardOutput.ReadToEndAsync(ct);
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
            timeout.CancelAfter(TimeSpan.FromSeconds(5));
            await process.WaitForExitAsync(timeout.Token).ConfigureAwait(false);
            var output = await readTask.ConfigureAwait(false);
            var line = output.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries).FirstOrDefault()?.Trim();
            return string.IsNullOrWhiteSpace(line) ? null : line;
        }
        catch
        {
            return null;
        }
    }

    private DriverSourceSearchResult NoResult(DriverSourceState state, string message) => new()
    {
        SourceId = Id,
        SourceName = DisplayName,
        State = state,
        Message = message
    };
}
