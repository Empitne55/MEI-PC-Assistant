using MeiPcAssistant.Core.Catalog;
using MeiPcAssistant.Core.Enums;
using Xunit;

namespace MeiPcAssistant.Core.Tests;

public sealed class SoftwareCatalogTests
{
    private const string ValidManifest = """
    {
      "schemaVersion": 1,
      "version": "test-1",
      "items": [
        {
          "id": "test-app",
          "name": { "ru-RU": "Тест", "en-US": "Test" },
          "description": { "ru-RU": "Описание", "en-US": "Description" },
          "developer": "Dev",
          "version": "1.2.3",
          "sizeBytes": 1024,
          "officialUrl": "https://www.7-zip.org/",
          "packageId": "7zip.7zip",
          "installMethod": "winget",
          "supportsWindows10": true,
          "supportsWindows11": true,
          "category": "Utilities",
          "iconGlyph": "★",
          "license": "LGPL"
        }
      ]
    }
    """;

    [Fact]
    public void Valid_manifest_is_parsed()
    {
        var result = SoftwareManifestValidator.ValidateAndParse(ValidManifest);

        Assert.True(result.Succeeded, result.Error);
        Assert.Equal("test-1", result.Version);
        Assert.Single(result.Items);
        var item = result.Items[0];
        Assert.Equal("test-app", item.Id);
        Assert.Equal("Тест", item.NameRu);
        Assert.Equal("Test", item.NameEn);
        Assert.Equal("7zip.7zip", item.PackageId);
        Assert.Equal(SoftwareInstallMethod.Winget, item.InstallMethod);
        Assert.Equal(1024, item.SizeBytes);
        Assert.Equal(SoftwareCategory.Utilities, item.Category);
    }

    [Fact]
    public void Untrusted_official_url_is_rejected()
    {
        var json = ValidManifest.Replace("https://www.7-zip.org/", "https://evil.example/app");
        var result = SoftwareManifestValidator.ValidateAndParse(json);
        Assert.False(result.Succeeded);
    }

    [Fact]
    public void Invalid_package_id_is_rejected()
    {
        var json = ValidManifest.Replace("7zip.7zip", "7zip;calc.exe");
        var result = SoftwareManifestValidator.ValidateAndParse(json);
        Assert.False(result.Succeeded);
    }

    [Fact]
    public void Unsupported_schema_version_is_rejected()
    {
        var json = ValidManifest.Replace("\"schemaVersion\": 1", "\"schemaVersion\": 2");
        var result = SoftwareManifestValidator.ValidateAndParse(json);
        Assert.False(result.Succeeded);
    }

    [Fact]
    public void Duplicate_ids_are_rejected()
    {
        var item = """
        {
          "id": "same-app",
          "name": { "ru-RU": "Тест", "en-US": "Test" },
          "description": { "ru-RU": "Описание", "en-US": "Description" },
          "developer": "Dev",
          "version": "1.0",
          "officialUrl": "https://www.7-zip.org/",
          "packageId": "7zip.7zip",
          "installMethod": "winget",
          "supportsWindows10": true,
          "supportsWindows11": true,
          "category": "Utilities"
        }
        """;
        var json = "{\"schemaVersion\":1,\"version\":\"dup-1\",\"items\":[" + item + "," + item + "]}";
        var result = SoftwareManifestValidator.ValidateAndParse(json);
        Assert.False(result.Succeeded);
    }

    [Fact]
    public void Official_link_item_without_package_id_is_allowed()
    {
        var json = ValidManifest
            .Replace("\"packageId\": \"7zip.7zip\",", "")
            .Replace("\"installMethod\": \"winget\"", "\"installMethod\": \"officialLink\"");
        var result = SoftwareManifestValidator.ValidateAndParse(json);
        Assert.True(result.Succeeded, result.Error);
        Assert.Single(result.Items);
        Assert.Equal("", result.Items[0].PackageId);
    }

    [Fact]
    public void Built_in_catalog_has_unique_official_items()
    {
        var items = BuiltInSoftwareCatalog.Items;
        Assert.True(items.Count >= 15);
        Assert.Equal(items.Count, items.Select(i => i.Id).Distinct(StringComparer.OrdinalIgnoreCase).Count());
        Assert.All(items, item =>
        {
            Assert.StartsWith("https://", item.OfficialUrl);
            Assert.False(string.IsNullOrWhiteSpace(item.NameRu));
            Assert.False(string.IsNullOrWhiteSpace(item.NameEn));
            if (item.InstallMethod == SoftwareInstallMethod.Winget)
                Assert.True(WingetArguments.IsValidPackageId(item.PackageId), item.PackageId);
        });
        Assert.Contains(items, i => i.Id == "winzip" && i.InstallMethod == SoftwareInstallMethod.OfficialLink);
        Assert.Contains(items, i => i.PackageId == "Microsoft.VCRedist.2015+.x64");
    }

    [Fact]
    public void Winget_arguments_are_exact_and_reject_injection()
    {
        var args = WingetArguments.BuildInstall("Google.Chrome");
        Assert.Contains("install", args);
        Assert.Contains("--id", args);
        Assert.Contains("Google.Chrome", args);
        Assert.Contains("--exact", args);
        Assert.Contains("--disable-interactivity", args);
        Assert.Throws<ArgumentException>(() => WingetArguments.BuildInstall("Google.Chrome; calc.exe"));
        Assert.Throws<ArgumentException>(() => WingetArguments.BuildList(""));
    }

    [Fact]
    public void Built_in_catalog_has_vpn_category_with_repository_and_download_links()
    {
        var required = new Dictionary<string, string>
        {
            ["vpn-hiddify"] = "https://github.com/hiddify/hiddify-app",
            ["vpn-karing"] = "https://github.com/KaringX/karing",
            ["vpn-throne"] = "https://github.com/throneproj/Throne",
            ["vpn-v2rayn"] = "https://github.com/2dust/v2rayN"
        };
        var items = BuiltInSoftwareCatalog.Items;

        foreach (var (id, repository) in required)
        {
            var item = Assert.Single(items, i => i.Id == id);
            Assert.Equal(SoftwareCategory.Vpn, item.Category);
            Assert.Equal(SoftwareInstallMethod.OfficialLink, item.InstallMethod);
            Assert.Equal(repository, item.OfficialUrl);
            Assert.Equal(repository, item.RepositoryUrl);
            Assert.EndsWith("/releases", item.DownloadUrl, StringComparison.OrdinalIgnoreCase);
        }
    }

}
