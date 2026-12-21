using MeiPcAssistant.Core.Models;

namespace MeiPcAssistant.Core.Contracts;

/// <summary>Локальный каталог программ и обновление его через подписанный/проверенный манифест.</summary>
public interface ISoftwareCatalogService
{
    Task<SoftwareCatalogSnapshot> LoadAsync(CancellationToken ct = default);
    Task<SoftwareCatalogRefreshResult> RefreshAsync(CancellationToken ct = default);
}
