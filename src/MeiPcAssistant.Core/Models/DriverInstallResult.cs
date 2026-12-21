namespace MeiPcAssistant.Core.Models;

/// <summary>Результат установки одного или нескольких драйверов через Windows Update.</summary>
public sealed class DriverInstallResult
{
    public DateTime CompletedAt { get; set; } = DateTime.Now;
    public bool Succeeded { get; set; }
    public bool RebootRequired { get; set; }
    public string Error { get; set; } = "";
    public List<string> InstalledTitles { get; } = new();
}
