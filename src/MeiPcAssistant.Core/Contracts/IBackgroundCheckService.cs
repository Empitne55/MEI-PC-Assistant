using MeiPcAssistant.Core.Models;

namespace MeiPcAssistant.Core.Contracts;

/// <summary>Фоновая проверка обновлений драйверов и управление уведомлениями.</summary>
public interface IBackgroundCheckService
{
    Task<BackgroundCheckResult> RunAsync(CancellationToken ct = default);
    void MarkNotified(IEnumerable<string> updateIds);
    void Snooze(IEnumerable<string> updateIds, TimeSpan duration);
    void Ignore(IEnumerable<string> updateIds);
}
