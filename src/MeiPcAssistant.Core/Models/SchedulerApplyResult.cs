namespace MeiPcAssistant.Core.Models;

/// <summary>Результат обновления задачи планировщика.</summary>
public sealed class SchedulerApplyResult
{
    public bool Succeeded { get; init; }
    public string Error { get; init; } = "";
}
