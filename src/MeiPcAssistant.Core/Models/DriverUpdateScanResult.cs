namespace MeiPcAssistant.Core.Models;

/// <summary>Результат поиска обновлений драйверов. Поиск ничего не устанавливает.</summary>
public sealed class DriverUpdateScanResult
{
    public DateTime CheckedAt { get; set; } = DateTime.Now;
    public bool Succeeded { get; set; }
    public string Error { get; set; } = "";
    public List<DriverUpdateInfo> Updates { get; } = new();
}
