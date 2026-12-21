namespace MeiGamingOptimizer.Core.Models;

public sealed class ScanResult
{
    public HardwareInfo Hardware { get; set; } = new();
    public WindowsInfo Windows { get; set; } = new();
    public List<AutostartEntry> Autostart { get; init; } = new();
    public List<Finding> Findings { get; init; } = new();
    public List<TweakState> TweakStates { get; init; } = new();
    public DateTime ScannedAt { get; init; } = DateTime.Now;
}
