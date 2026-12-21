using MeiPcAssistant.Core.Models;

namespace MeiPcAssistant.Core.Contracts;

/// <summary>Официальный источник драйверов. Реализации не устанавливают драйверы самостоятельно.</summary>
public interface IDriverSource
{
    string Id { get; }
    string DisplayName { get; }
    Task<DriverSourceSearchResult> SearchAsync(DriverSearchContext context, CancellationToken ct = default);
}
