using MeiPcAssistant.Core.Models;

namespace MeiPcAssistant.Core.Contracts;

public interface IDriverUpdateService
{
    /// <summary>
    /// Поиск доступных обновлений драйверов через штатный Windows Update.
    /// Ничего не скачивает и не устанавливает.
    /// </summary>
    Task<DriverUpdateScanResult> CheckWindowsUpdateAsync(CancellationToken ct = default);

    /// <summary>
    /// Устанавливает явно выбранные обновления через Windows Update.
    /// Требует подтверждения пользователя в UI и прав администратора (UAC).
    /// </summary>
    Task<DriverInstallResult> InstallDriversAsync(
        IReadOnlyCollection<string> updateIds,
        CancellationToken ct = default);
}
