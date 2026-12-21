namespace MeiGamingOptimizer.Core.Enums;

/// <summary>Классификация найденной проблемы.</summary>
public enum Severity
{
    /// <summary>Требует немедленного внимания (риск безопасности/стабильности).</summary>
    Critical = 0,

    /// <summary>Важно исправить, влияет на производительность/стабильность.</summary>
    Important = 1,

    /// <summary>Рекомендуется проверить.</summary>
    Check = 2,

    /// <summary>Не требует изменений.</summary>
    Ok = 3,

    /// <summary>Не поддерживается данным оборудованием/системой.</summary>
    NotSupported = 4
}
