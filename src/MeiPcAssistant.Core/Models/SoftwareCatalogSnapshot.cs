namespace MeiPcAssistant.Core.Models;

public sealed class SoftwareCatalogSnapshot
{
    public string Version { get; init; } = "";
    public bool IsBuiltIn { get; init; } = true;
    public bool IsFromCache { get; init; }
    public IReadOnlyList<SoftwareCatalogItem> Items { get; init; } = Array.Empty<SoftwareCatalogItem>();
}

public sealed class SoftwareCatalogRefreshResult
{
    public bool Succeeded { get; init; }
    public string Error { get; init; } = "";
    public SoftwareCatalogSnapshot? Snapshot { get; init; }
}
