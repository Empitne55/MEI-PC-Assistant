namespace MeiPcAssistant.Core.Models;

public sealed class PackageInstallResult
{
    public bool Succeeded { get; init; }
    public bool Verified { get; init; }
    public int ExitCode { get; init; }
    public string Output { get; init; } = "";
    public string Error { get; init; } = "";
}

public sealed class WingetAvailability
{
    public bool Available { get; init; }
    public string Version { get; init; } = "";
    public string Error { get; init; } = "";
}
