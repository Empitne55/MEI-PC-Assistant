using MeiPcAssistant.Core.Models;

namespace MeiPcAssistant.Core.Contracts;

/// <summary>Установка программы выбранным безопасным способом. Никаких скрытых действий.</summary>
public interface ISoftwareInstallService
{
    Task<WingetAvailability> CheckWingetAsync(CancellationToken ct = default);
    Task<PackageInstallResult> InstallAsync(SoftwareCatalogItem item, CancellationToken ct = default);
}
