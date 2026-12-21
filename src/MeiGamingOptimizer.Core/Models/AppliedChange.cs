namespace MeiGamingOptimizer.Core.Models;

/// <summary>Запись о применённом изменении (резервная копия для отката).</summary>
public sealed class AppliedChange
{
    public long Id { get; init; }
    /// <summary>Ключ, напр. "tweak:disable_ads_explorer".</summary>
    public string ChangeKey { get; init; } = "";
    public string Description { get; init; } = "";
    public string TargetKind { get; init; } = "Registry";
    /// <summary>Полный путь реестра, напр. "HKCU\Software\...\Explorer\Advanced".</summary>
    public string TargetKey { get; init; } = "";
    public string ValueName { get; init; } = "";
    public string ValueKind { get; init; } = "";
    /// <summary>Сериализованное исходное значение; null = значения не существовало.</summary>
    public string? OriginalValue { get; init; }
    public string? NewValue { get; init; }
    public string? GroupId { get; init; }
    public bool RequiresElevation { get; init; }
    public DateTime AppliedAt { get; init; }
    public bool Reverted { get; init; }
    public DateTime? RevertedAt { get; init; }
}
