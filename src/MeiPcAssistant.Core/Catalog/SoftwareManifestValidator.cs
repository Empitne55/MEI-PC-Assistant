using System.Text.Json;
using System.Text.RegularExpressions;
using MeiPcAssistant.Core.Enums;
using MeiPcAssistant.Core.Models;

namespace MeiPcAssistant.Core.Catalog;

public sealed class SoftwareCatalogParseResult
{
    public bool Succeeded { get; init; }
    public string Error { get; init; } = "";
    public string Version { get; init; } = "";
    public IReadOnlyList<SoftwareCatalogItem> Items { get; init; } = Array.Empty<SoftwareCatalogItem>();

    public static SoftwareCatalogParseResult Fail(string error)
        => new() { Error = error };
}

/// <summary>
/// Строгая проверка JSON-манифеста каталога. Манифест не может запускать код:
/// поддерживаются только справочные поля, HTTPS-ссылки доверенных производителей
/// и WinGet-идентификаторы.
/// </summary>
public static class SoftwareManifestValidator
{
    private const int MaxItems = 200;

    private static readonly Regex IdRegex =
        new("^[a-z0-9][a-z0-9-]{1,62}$", RegexOptions.Compiled);

    private static readonly Regex PackageIdRegex =
        new("^[A-Za-z0-9][A-Za-z0-9._+-]{0,127}$", RegexOptions.Compiled);

    private static readonly HashSet<string> AllowedHosts = new(StringComparer.OrdinalIgnoreCase)
    {
        "google.com", "google.ru", "mozilla.org", "opera.com", "yandex.ru", "yandex.com",
        "win-rar.com", "7-zip.org", "winzip.com", "msi.com", "guru3d.com", "steampowered.com",
        "valvesoftware.com", "discord.com", "obsproject.com", "videolan.org", "telegram.org",
        "libreoffice.org", "microsoft.com", "github.com", "aka.ms", "dotnet.microsoft.com"
    };

    public static SoftwareCatalogParseResult ValidateAndParse(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
            return SoftwareCatalogParseResult.Fail("manifest is empty");

        try
        {
            using var document = JsonDocument.Parse(json,
                new JsonDocumentOptions { MaxDepth = 32 });
            var root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object)
                return SoftwareCatalogParseResult.Fail("manifest root must be an object");

            if (!root.TryGetProperty("schemaVersion", out var schemaEl) ||
                schemaEl.ValueKind != JsonValueKind.Number ||
                !schemaEl.TryGetInt32(out var schemaVersion) ||
                schemaVersion != 1)
                return SoftwareCatalogParseResult.Fail("unsupported schemaVersion");

            if (!TryRequiredString(root, "version", 64, out var version))
                return SoftwareCatalogParseResult.Fail("version is missing or invalid");

            if (!root.TryGetProperty("items", out var itemsEl) ||
                itemsEl.ValueKind != JsonValueKind.Array)
                return SoftwareCatalogParseResult.Fail("items must be an array");

            var count = itemsEl.GetArrayLength();
            if (count < 1 || count > MaxItems)
                return SoftwareCatalogParseResult.Fail("items count is out of range");

            var items = new List<SoftwareCatalogItem>(count);
            var ids = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var itemEl in itemsEl.EnumerateArray())
            {
                var item = ParseItem(itemEl, out var error);
                if (item is null)
                    return SoftwareCatalogParseResult.Fail(error);
                if (!ids.Add(item.Id))
                    return SoftwareCatalogParseResult.Fail("duplicate item id: " + item.Id);
                items.Add(item);
            }

            return new SoftwareCatalogParseResult
            {
                Succeeded = true,
                Version = version,
                Items = items
            };
        }
        catch (JsonException ex)
        {
            return SoftwareCatalogParseResult.Fail("invalid JSON: " + ex.Message);
        }
    }

    private static SoftwareCatalogItem? ParseItem(JsonElement el, out string error)
    {
        error = "";
        if (el.ValueKind != JsonValueKind.Object)
        {
            error = "item must be an object";
            return null;
        }

        if (!TryRequiredString(el, "id", 64, out var id) || !IdRegex.IsMatch(id))
        {
            error = "item id is invalid";
            return null;
        }

        if (!TryLocalizedText(el, "name", 200, out var nameRu, out var nameEn))
        {
            error = $"item {id}: name.ru-RU/name.en-US is invalid";
            return null;
        }

        if (!TryLocalizedText(el, "description", 1000, out var descriptionRu, out var descriptionEn))
        {
            error = $"item {id}: description.ru-RU/description.en-US is invalid";
            return null;
        }

        if (!TryRequiredString(el, "developer", 200, out var developer))
        {
            error = $"item {id}: developer is required";
            return null;
        }

        if (!el.TryGetProperty("version", out var versionEl) ||
            versionEl.ValueKind != JsonValueKind.String)
        {
            error = $"item {id}: version must be a string";
            return null;
        }

        var version = (versionEl.GetString() ?? "").Trim();
        if (version.Length > 64)
        {
            error = $"item {id}: version is too long";
            return null;
        }

        long? sizeBytes = null;
        if (el.TryGetProperty("sizeBytes", out var sizeEl) &&
            sizeEl.ValueKind != JsonValueKind.Null)
        {
            if (sizeEl.ValueKind != JsonValueKind.Number ||
                !sizeEl.TryGetInt64(out var size) ||
                size < 0)
            {
                error = $"item {id}: sizeBytes is invalid";
                return null;
            }
            sizeBytes = size;
        }

        if (!TryRequiredString(el, "officialUrl", 500, out var officialUrl) ||
            !TryTrustedHttpsUrl(officialUrl))
        {
            error = $"item {id}: officialUrl must be a trusted HTTPS address";
            return null;
        }

        string packageId = "";
        if (el.TryGetProperty("packageId", out var packageEl))
        {
            if (packageEl.ValueKind != JsonValueKind.String)
            {
                error = $"item {id}: packageId must be a string";
                return null;
            }
            packageId = (packageEl.GetString() ?? "").Trim();
            if (packageId.Length > 128)
            {
                error = $"item {id}: packageId is too long";
                return null;
            }
        }

        if (!TryRequiredString(el, "installMethod", 32, out var methodText))
        {
            error = $"item {id}: installMethod is required";
            return null;
        }

        SoftwareInstallMethod method;
        if (string.Equals(methodText, "winget", StringComparison.OrdinalIgnoreCase))
            method = SoftwareInstallMethod.Winget;
        else if (string.Equals(methodText, "officialLink", StringComparison.OrdinalIgnoreCase))
            method = SoftwareInstallMethod.OfficialLink;
        else
        {
            error = $"item {id}: unsupported installMethod";
            return null;
        }

        if (method == SoftwareInstallMethod.Winget && !PackageIdRegex.IsMatch(packageId))
        {
            error = $"item {id}: packageId is required for winget";
            return null;
        }
        if (method == SoftwareInstallMethod.OfficialLink && packageId.Length > 0 &&
            !PackageIdRegex.IsMatch(packageId))
        {
            error = $"item {id}: packageId is invalid";
            return null;
        }

        if (!TryRequiredBool(el, "supportsWindows10", out var supportsWin10) ||
            !TryRequiredBool(el, "supportsWindows11", out var supportsWin11))
        {
            error = $"item {id}: supportsWindows10/supportsWindows11 must be booleans";
            return null;
        }

        if (!TryRequiredString(el, "category", 32, out var categoryText) ||
            !Enum.TryParse<SoftwareCategory>(categoryText, true, out var category) ||
            !Enum.IsDefined(category))
        {
            error = $"item {id}: category is invalid";
            return null;
        }

        var iconGlyph = "◆";
        if (el.TryGetProperty("iconGlyph", out var iconEl))
        {
            if (iconEl.ValueKind != JsonValueKind.String)
            {
                error = $"item {id}: iconGlyph must be a string";
                return null;
            }
            var icon = (iconEl.GetString() ?? "").Trim();
            if (icon.Length > 4)
            {
                error = $"item {id}: iconGlyph is too long";
                return null;
            }
            if (icon.Length > 0) iconGlyph = icon;
        }

        var license = "";
        if (el.TryGetProperty("license", out var licenseEl))
        {
            if (licenseEl.ValueKind != JsonValueKind.String)
            {
                error = $"item {id}: license must be a string";
                return null;
            }
            license = (licenseEl.GetString() ?? "").Trim();
            if (license.Length > 100)
            {
                error = $"item {id}: license is too long";
                return null;
            }
        }

        return new SoftwareCatalogItem
        {
            Id = id,
            NameRu = nameRu,
            NameEn = nameEn,
            DescriptionRu = descriptionRu,
            DescriptionEn = descriptionEn,
            Developer = developer,
            Version = version,
            SizeBytes = sizeBytes,
            OfficialUrl = officialUrl,
            PackageId = packageId,
            InstallMethod = method,
            SupportsWindows10 = supportsWin10,
            SupportsWindows11 = supportsWin11,
            Category = category,
            IconGlyph = iconGlyph,
            License = license
        };
    }

    private static bool TryRequiredString(JsonElement obj, string name, int maxLength, out string value)
    {
        value = "";
        if (!obj.TryGetProperty(name, out var el) ||
            el.ValueKind != JsonValueKind.String)
            return false;
        var text = (el.GetString() ?? "").Trim();
        if (text.Length == 0 || text.Length > maxLength)
            return false;
        value = text;
        return true;
    }

    private static bool TryRequiredBool(JsonElement obj, string name, out bool value)
    {
        value = false;
        if (!obj.TryGetProperty(name, out var el))
            return false;
        if (el.ValueKind == JsonValueKind.True) { value = true; return true; }
        if (el.ValueKind == JsonValueKind.False) { value = false; return true; }
        return false;
    }

    private static bool TryLocalizedText(
        JsonElement obj,
        string property,
        int maxLength,
        out string ru,
        out string en)
    {
        ru = "";
        en = "";
        if (!obj.TryGetProperty(property, out var textEl) ||
            textEl.ValueKind != JsonValueKind.Object)
            return false;
        return TryLocalizedValue(textEl, "ru-RU", maxLength, out ru) &&
               TryLocalizedValue(textEl, "en-US", maxLength, out en);
    }

    private static bool TryLocalizedValue(
        JsonElement obj,
        string language,
        int maxLength,
        out string value)
    {
        value = "";
        if (!obj.TryGetProperty(language, out var el) ||
            el.ValueKind != JsonValueKind.String)
            return false;
        var text = (el.GetString() ?? "").Trim();
        if (text.Length == 0 || text.Length > maxLength)
            return false;
        value = text;
        return true;
    }

    private static bool TryTrustedHttpsUrl(string value)
    {
        if (!Uri.TryCreate(value, UriKind.Absolute, out var uri))
            return false;
        if (uri.Scheme != Uri.UriSchemeHttps || !string.IsNullOrEmpty(uri.UserInfo) ||
            !uri.IsDefaultPort || string.IsNullOrWhiteSpace(uri.Host))
            return false;

        foreach (var allowed in AllowedHosts)
        {
            if (string.Equals(uri.Host, allowed, StringComparison.OrdinalIgnoreCase) ||
                uri.Host.EndsWith("." + allowed, StringComparison.OrdinalIgnoreCase))
                return true;
        }
        return false;
    }
}
