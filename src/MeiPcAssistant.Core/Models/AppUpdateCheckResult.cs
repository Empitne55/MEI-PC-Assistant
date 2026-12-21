namespace MeiPcAssistant.Core.Models;

public sealed class AppUpdateCheckResult
{
    public bool Succeeded { get; init; }
    public string Error { get; init; } = "";
    public string CurrentVersion { get; init; } = "";
    public string LatestVersion { get; init; } = "";
    public bool IsUpdateAvailable { get; init; }
    public bool NoReleasePublished { get; init; }
    public string ReleaseTitle { get; init; } = "";
    public string ReleaseNotes { get; init; } = "";
    public string ReleasePageUrl { get; init; } = "";
    public string? InstallerName { get; init; }
    public string? InstallerDownloadUrl { get; init; }
    public long InstallerSizeBytes { get; init; }
    public string? ExpectedSha256 { get; init; }
}
