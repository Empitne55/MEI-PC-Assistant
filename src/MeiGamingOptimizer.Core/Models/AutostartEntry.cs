namespace MeiGamingOptimizer.Core.Models;
using MeiGamingOptimizer.Core.Enums;

public sealed class AutostartEntry
{
    public string Name { get; init; } = "";
    public string Command { get; init; } = "";
    public string Location { get; init; } = "";
    public AutostartSource Source { get; init; }
    public bool Enabled { get; init; } = true;
    public bool IsPerUser { get; init; }
    public string? Publisher { get; init; }
    public string? Description { get; init; }
}
