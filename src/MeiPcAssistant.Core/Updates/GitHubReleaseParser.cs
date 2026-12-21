using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using MeiPcAssistant.Core.Models;

namespace MeiPcAssistant.Core.Updates;

/// <summary>Разбор ответа GitHub Releases и сравнение версий. Не выполняет сетевых вызовов.</summary>
public static class GitHubReleaseParser
{
    public static string NormalizeVersion(string? raw)
    {
        var value = (raw ?? "").Trim();
        if (value.StartsWith('v') || value.StartsWith('V'))
            value = value[1..];
        return string.IsNullOrWhiteSpace(value) ? "0.0.0" : value;
    }

    /// <summary>Положительное число, если latest новее current.</summary>
    public static int CompareVersions(string current, string latest)
    {
        var c = NormalizeVersion(current);
        var l = NormalizeVersion(latest);
        var (cCore, cPre) = SplitPrerelease(c);
        var (lCore, lPre) = SplitPrerelease(l);

        var cParts = ParseParts(cCore);
        var lParts = ParseParts(lCore);
        var length = Math.Max(cParts.Length, lParts.Length);
        for (var i = 0; i < length; i++)
        {
            var cv = i < cParts.Length ? cParts[i] : 0;
            var lv = i < lParts.Length ? lParts[i] : 0;
            if (cv != lv) return lv.CompareTo(cv);
        }

        if (cPre is null && lPre is null) return 0;
        if (cPre is null) return -1; // latest — prerelease, current — release
        if (lPre is null) return 1;
        return string.Compare(lPre, cPre, StringComparison.OrdinalIgnoreCase);
    }

    public static string Sha256Hex(byte[] data)
        => Convert.ToHexString(SHA256.HashData(data)).ToLowerInvariant();

    public static AppUpdateCheckResult ParseReleaseJson(string json, string currentVersion)
    {
        using var doc = JsonDocument.Parse(json);
        var root = doc.RootElement;
        if (root.ValueKind != JsonValueKind.Object)
            throw new FormatException("GitHub release response is not an object.");

        var tag = GetString(root, "tag_name");
        if (string.IsNullOrWhiteSpace(tag))
            throw new FormatException("GitHub release has no tag_name.");

        var latest = NormalizeVersion(tag);
        var current = NormalizeVersion(currentVersion);
        var page = GetString(root, "html_url");
        if (string.IsNullOrWhiteSpace(page))
            page = ApplicationLinks.ReleasesPage;

        string? installerName = null;
        string? installerUrl = null;
        long installerSize = 0;
        string? expectedSha = null;

        if (root.TryGetProperty("assets", out var assets) && assets.ValueKind == JsonValueKind.Array)
        {
            JsonElement? chosen = null;
            foreach (var asset in assets.EnumerateArray())
            {
                var assetName = GetString(asset, "name");
                if (!IsInstallerAsset(assetName)) continue;
                if (chosen is null || assetName.Contains("setup", StringComparison.OrdinalIgnoreCase)
                    || assetName.Contains("installer", StringComparison.OrdinalIgnoreCase))
                {
                    chosen = asset;
                    if (assetName.Contains("setup", StringComparison.OrdinalIgnoreCase)
                        || assetName.Contains("installer", StringComparison.OrdinalIgnoreCase))
                        break;
                }
            }

            if (chosen is JsonElement chosenAsset)
            {
                installerName = GetString(chosenAsset, "name");
                var url = GetString(chosenAsset, "browser_download_url");
                if (Uri.TryCreate(url, UriKind.Absolute, out var uri) && uri.Scheme == Uri.UriSchemeHttps)
                    installerUrl = url;
                if (chosenAsset.TryGetProperty("size", out var size) && size.TryGetInt64(out var sizeValue))
                    installerSize = sizeValue;
                var digest = GetString(chosenAsset, "digest");
                if (digest.StartsWith("sha256:", StringComparison.OrdinalIgnoreCase))
                {
                    var candidate = digest[7..].Trim().ToLowerInvariant();
                    if (candidate.Length == 64 && candidate.All(Uri.IsHexDigit))
                        expectedSha = candidate;
                }
            }
        }

        return new AppUpdateCheckResult
        {
            Succeeded = true,
            CurrentVersion = current,
            LatestVersion = latest,
            IsUpdateAvailable = CompareVersions(current, latest) > 0,
            ReleaseTitle = GetString(root, "name") is { Length: > 0 } name ? name : tag,
            ReleaseNotes = GetString(root, "body"),
            ReleasePageUrl = page,
            InstallerName = installerName ?? "",
            InstallerDownloadUrl = installerUrl ?? "",
            InstallerSizeBytes = installerSize,
            ExpectedSha256 = expectedSha ?? ""
        };
    }

    private static bool IsInstallerAsset(string? name)
    {
        if (string.IsNullOrWhiteSpace(name)) return false;
        var lower = name.ToLowerInvariant();
        if (lower.EndsWith(".sha256") || lower.EndsWith(".sig")) return false;
        return lower.EndsWith(".exe") || lower.EndsWith(".msi");
    }

    private static string GetString(JsonElement element, string property)
    {
        if (!element.TryGetProperty(property, out var value)) return "";
        return value.ValueKind == JsonValueKind.String ? value.GetString() ?? "" : "";
    }

    private static (string Core, string? Pre) SplitPrerelease(string value)
    {
        var dash = value.IndexOf('-');
        if (dash < 0) return (value, null);
        return (value[..dash], value[(dash + 1)..]);
    }

    private static int[] ParseParts(string core)
    {
        var parts = core.Split('.');
        var result = new int[parts.Length];
        for (var i = 0; i < parts.Length; i++)
        {
            if (!int.TryParse(parts[i], out var value))
                throw new FormatException($"Invalid version: {core}");
            result[i] = value;
        }
        return result;
    }
}
