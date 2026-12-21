namespace MeiGamingOptimizer.Core.Enums;

/// <summary>Категория системной настройки (твика).</summary>
public enum TweakCategory
{
    /// <summary>Безопасные и рекомендуемые.</summary>
    Safe = 0,

    /// <summary>Индивидуальные — применимость проверяется по конфигурации.</summary>
    Individual = 1,

    /// <summary>Опасные/нежелательные — по умолчанию запрещены к отключению.</summary>
    Dangerous = 2
}
