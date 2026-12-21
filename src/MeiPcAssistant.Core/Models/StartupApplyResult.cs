namespace MeiPcAssistant.Core.Models;

/// <summary>Результат обновления записей автозагрузки пользователя.</summary>
public sealed class StartupApplyResult
{
    public bool Succeeded { get; init; }
    public string Error { get; init; } = "";
}
