namespace MeiGamingOptimizer.Core.Models;
using MeiGamingOptimizer.Core.Enums;

public sealed class Finding
{
    public string Title { get; init; } = "";
    public string Description { get; init; } = "";
    public string Recommendation { get; init; } = "";
    public Severity Severity { get; init; }
    public string Category { get; init; } = "";
    public bool Actionable { get; init; }
}
