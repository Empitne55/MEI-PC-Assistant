using MeiPcAssistant.Core;
using MeiPcAssistant.Core.Updates;
using Xunit;

namespace MeiPcAssistant.Core.Tests;

public class AppUpdateTests
{
    [Fact]
    public void NormalizeVersion_strips_prefix_and_handles_empty()
    {
        Assert.Equal("1.2.3", GitHubReleaseParser.NormalizeVersion("v1.2.3"));
        Assert.Equal("1.2.3", GitHubReleaseParser.NormalizeVersion(" 1.2.3 "));
        Assert.Equal("0.0.0", GitHubReleaseParser.NormalizeVersion(null));
        Assert.Equal("0.0.0", GitHubReleaseParser.NormalizeVersion(" "));
    }

    [Fact]
    public void CompareVersions_detects_newer_release()
    {
        Assert.True(GitHubReleaseParser.CompareVersions("0.1.0", "0.2.0") > 0);
        Assert.True(GitHubReleaseParser.CompareVersions("0.2.0", "0.1.9") < 0);
        Assert.Equal(0, GitHubReleaseParser.CompareVersions("v1.0.0", "1.0.0"));
        Assert.True(GitHubReleaseParser.CompareVersions("1.0.0-beta.1", "1.0.0") > 0);
        Assert.True(GitHubReleaseParser.CompareVersions("1.0.0", "1.0.0-beta.2") < 0);
    }

    [Fact]
    public void ParseReleaseJson_extracts_installer_and_checksum()
    {
        const string json = """
        {
          "tag_name": "v0.2.0",
          "name": "MEI PC Assistant 0.2.0",
          "body": "Release notes",
          "html_url": "https://github.com/Empitne55/MEI-PC-Assistant/releases/tag/v0.2.0",
          "assets": [
            {
              "name": "MEI-PC-Assistant-Portable.zip",
              "browser_download_url": "https://github.com/Empitne55/MEI-PC-Assistant/releases/download/v0.2.0/MEI-PC-Assistant-Portable.zip",
              "size": 123,
              "digest": "sha256:0000000000000000000000000000000000000000000000000000000000000000"
            },
            {
              "name": "MEI-PC-Assistant-Setup-0.2.0.exe",
              "browser_download_url": "https://github.com/Empitne55/MEI-PC-Assistant/releases/download/v0.2.0/MEI-PC-Assistant-Setup-0.2.0.exe",
              "size": 456,
              "digest": "sha256:aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa"
            }
          ]
        }
        """;

        var result = GitHubReleaseParser.ParseReleaseJson(json, "0.1.0");

        Assert.True(result.Succeeded);
        Assert.True(result.IsUpdateAvailable);
        Assert.Equal("0.2.0", result.LatestVersion);
        Assert.Equal("MEI PC Assistant 0.2.0", result.ReleaseTitle);
        Assert.Equal("Release notes", result.ReleaseNotes);
        Assert.Equal("MEI-PC-Assistant-Setup-0.2.0.exe", result.InstallerName);
        Assert.Equal(456, result.InstallerSizeBytes);
        Assert.Equal("aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa", result.ExpectedSha256);
        Assert.EndsWith("Setup-0.2.0.exe", result.InstallerDownloadUrl);
    }

    [Fact]
    public void ParseReleaseJson_reports_no_update_when_version_is_current()
    {
        const string json = """
        {"tag_name":"v0.1.0","name":"0.1.0","body":"","html_url":"https://github.com/Empitne55/MEI-PC-Assistant/releases/tag/v0.1.0","assets":[]}
        """;
        var result = GitHubReleaseParser.ParseReleaseJson(json, "0.1.0");
        Assert.True(result.Succeeded);
        Assert.False(result.IsUpdateAvailable);
        Assert.Equal("0.1.0", result.LatestVersion);
    }

    [Fact]
    public void ParseReleaseJson_fails_without_tag_name()
    {
        Assert.Throws<FormatException>(() =>
            GitHubReleaseParser.ParseReleaseJson("{\"name\":\"no tag\"}", "0.1.0"));
    }

    [Fact]
    public void ParseReleaseJson_without_installer_asset_leaves_download_empty()
    {
        const string json = """
        {"tag_name":"v0.3.0","name":"0.3.0","body":"notes","html_url":"https://github.com/Empitne55/MEI-PC-Assistant/releases/tag/v0.3.0","assets":[]}
        """;
        var result = GitHubReleaseParser.ParseReleaseJson(json, "0.1.0");
        Assert.True(result.Succeeded);
        Assert.True(result.IsUpdateAvailable);
        Assert.Equal("", result.InstallerDownloadUrl);
        Assert.Equal("", result.ExpectedSha256);
    }

    [Fact]
    public void Sha256Hex_matches_known_value()
    {
        Assert.Equal(
            "e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855",
            GitHubReleaseParser.Sha256Hex(Array.Empty<byte>()));
    }

    [Fact]
    public void ApplicationLinks_use_official_project_urls()
    {
        Assert.Equal("https://github.com/Empitne55/MEI-PC-Assistant", ApplicationLinks.GitHub);
        Assert.Equal("https://t.me/meipcassis", ApplicationLinks.Telegram);
        Assert.Equal("https://donatex.gg/donate/emp1", ApplicationLinks.Donation);
        Assert.Equal("https://github.com/Empitne55/MEI-PC-Assistant/releases", ApplicationLinks.ReleasesPage);
    }
}
