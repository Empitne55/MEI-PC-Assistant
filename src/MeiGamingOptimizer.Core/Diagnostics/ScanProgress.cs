namespace MeiGamingOptimizer.Core.Diagnostics;

/// <summary>Прогресс полного сканирования.</summary>
public sealed class ScanProgress
{
    public string Stage { get; init; } = "";
    public int Percent { get; init; }
    public string? Detail { get; init; }

    public ScanProgress(string stage, int percent, string? detail = null)
    {
        Stage = stage;
        Percent = Math.Clamp(percent, 0, 100);
        Detail = detail;
    }
}
