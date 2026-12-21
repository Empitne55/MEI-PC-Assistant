namespace MeiPcAssistant.Core.Models;
using MeiPcAssistant.Core.Enums;

/// <summary>Статичная карточка системной настройки из каталога.</summary>
public sealed class TweakDefinition
{
    public string Id { get; init; } = "";
    public string Title { get; init; } = "";
    public string Description { get; init; } = "";
    public string Reason { get; init; } = "";
    public string ExpectedEffect { get; init; } = "";
    public string Risks { get; init; } = "";
    public TweakCategory Category { get; init; }
    public TweakGroup Group { get; init; }
    public bool RequiresElevation { get; init; }

    /// <summary>Настройка применима только к Windows 11 (build 22000+).</summary>
    public bool Windows11Only { get; init; }

    /// <summary>"HKCU" или "HKLM".</summary>
    public string RegistryRoot { get; init; } = "HKCU";
    public string RegistryPath { get; init; } = "";
    public string ValueName { get; init; } = "";
    /// <summary>"DWord" | "QWord" | "String".</summary>
    public string ValueKind { get; init; } = "DWord";
    public object RecommendedValue { get; init; } = 0;

    /// <summary>Человекочитаемое предлагаемое состояние.</summary>
    public string RecommendedStateText { get; init; } = "";
}

/// <summary>Текущее состояние настройки, полученное сканированием.</summary>
public sealed class TweakState
{
    public TweakDefinition Definition { get; init; } = new();
    public object? CurrentValue { get; init; }
    public string CurrentValueText { get; init; } = "";
    public bool IsRecommended { get; init; }
    public bool IsApplicable { get; init; } = true;
    public bool IsNotApplicable => !IsApplicable;
    public bool AppliedByMe { get; init; }
    public bool RequiresElevationUnmet { get; init; }
}
