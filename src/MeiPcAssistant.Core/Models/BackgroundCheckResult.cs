namespace MeiPcAssistant.Core.Models;

/// <summary>Результат одного фонового цикла проверки драйверов.</summary>
public sealed class BackgroundCheckResult
{
    public bool Executed { get; init; }
    public bool Succeeded { get; init; }
    public string SkipReason { get; init; } = "";
    public string Error { get; init; } = "";
    public DateTimeOffset CheckedAt { get; init; }
    public int UpdateCount { get; init; }
    public IReadOnlyList<DriverUpdateInfo> NewUpdates { get; init; } = Array.Empty<DriverUpdateInfo>();
}
