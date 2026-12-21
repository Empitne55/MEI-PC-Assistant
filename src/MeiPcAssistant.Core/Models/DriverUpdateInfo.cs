namespace MeiPcAssistant.Core.Models;

/// <summary>Кандидат обновления драйвера, найденный штатным источником (Windows Update).</summary>
public sealed class DriverUpdateInfo
{
    public string Title { get; set; } = "";
    public string DriverClass { get; set; } = "";
    public string Manufacturer { get; set; } = "";
    public string Model { get; set; } = "";
    public string Provider { get; set; } = "";
    public DateTime? DriverDate { get; set; }
    public List<string> HardwareIds { get; } = new();
    public long SizeBytes { get; set; }
    public string UpdateId { get; set; } = "";
    public bool IsDownloaded { get; set; }

    public string HardwareIdText => string.Join("; ", HardwareIds);
}
