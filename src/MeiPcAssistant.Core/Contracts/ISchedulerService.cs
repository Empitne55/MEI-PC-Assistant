using MeiPcAssistant.Core.Models;

namespace MeiPcAssistant.Core.Contracts;

/// <summary>Регистрация и удаление фоновой задачи Windows Task Scheduler.</summary>
public interface ISchedulerService
{
    Task<SchedulerApplyResult> ApplyAsync(AppSettings settings, CancellationToken ct = default);
}
