namespace MeiGamingOptimizer.Core.Models;

public sealed class HistoryRecord
{
    public long Id { get; init; }
    public DateTime ScannedAt { get; init; }
    public int FindingsCount { get; init; }
    public int CriticalCount { get; init; }
    public int ImportantCount { get; init; }
    public string HardwareSummary { get; init; } = "";
    public string WindowsSummary { get; init; } = "";
}
