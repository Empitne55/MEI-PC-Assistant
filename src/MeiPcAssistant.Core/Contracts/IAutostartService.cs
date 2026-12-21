namespace MeiPcAssistant.Core.Contracts;
using MeiPcAssistant.Core.Diagnostics;
using MeiPcAssistant.Core.Models;

public interface IAutostartService
{
    Task<List<AutostartEntry>> GetAutostartEntriesAsync(CancellationToken ct = default);

    /// <summary>Включает или отключает запись через StartupApproved, не удаляя саму запись автозагрузки.</summary>
    Task<OperationResult> SetEnabledAsync(AutostartEntry entry, bool enabled, CancellationToken ct = default);
}
