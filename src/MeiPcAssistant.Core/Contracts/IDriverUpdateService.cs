using MeiPcAssistant.Core.Models;

namespace MeiPcAssistant.Core.Contracts;

public interface IDriverUpdateService
{
    /// <summary>
    /// Поиск доступных обновлений драйверов через штатный Windows Update.
    /// Ничего не скачивает и не устанавливает.
    /// </summary>
    Task<DriverUpdateScanResult> CheckWindowsUpdateAsync(CancellationToken ct = default);
}
