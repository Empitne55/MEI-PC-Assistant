using MeiGamingOptimizer.Core.Enums;
using MeiGamingOptimizer.Core.Models;

namespace MeiGamingOptimizer.Infrastructure.Optimization;

/// <summary>Каталог безопасных системных настроек (проверенное подмножество).</summary>
public static class RegistryTweakCatalog
{
    public static IReadOnlyList<TweakDefinition> All { get; } = Build();

    private static List<TweakDefinition> Build() => new()
    {
        new()
        {
            Id = "disable_start_suggestions",
            Title = "Отключить предложения в меню «Пуск»",
            Description = "Убирает рекламные и рекомендуемые приложения в меню «Пуск».",
            Reason = "Снижает фоновую активность ContentDeliveryManager.",
            ExpectedEffect = "Чище меню «Пуск», меньше фоновых обращений.",
            Risks = "Нет. Только косметика и рекомендации.",
            Category = TweakCategory.Safe,
            RequiresElevation = false,
            RegistryRoot = "HKCU",
            RegistryPath = @"Software\Microsoft\Windows\CurrentVersion\ContentDeliveryManager",
            ValueName = "SystemPaneSuggestionsEnabled",
            ValueKind = "DWord",
            RecommendedValue = 0,
            RecommendedStateText = "0 (выключено)"
        },
        new()
        {
            Id = "disable_ads_explorer",
            Title = "Отключить рекламу в проводнике",
            Description = "Отключает уведомления об OneDrive и подсказки в проводнике.",
            Reason = "Проводник не должен показывать рекламу.",
            ExpectedEffect = "Меньше навязчивых уведомлений.",
            Risks = "Нет.",
            Category = TweakCategory.Safe,
            RequiresElevation = false,
            RegistryRoot = "HKCU",
            RegistryPath = @"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced",
            ValueName = "ShowSyncProviderNotifications",
            ValueKind = "DWord",
            RecommendedValue = 0,
            RecommendedStateText = "0 (выключено)"
        },
        new()
        {
            Id = "disable_tailored_experiences",
            Title = "Отключить «адаптированные» предложения",
            Description = "Запрещает использовать диагностику для персонализированной рекламы.",
            Reason = "Сокращает телеметрию и рекламные рекомендации.",
            ExpectedEffect = "Меньше персонализированных предложений.",
            Risks = "Нет.",
            Category = TweakCategory.Safe,
            RequiresElevation = false,
            RegistryRoot = "HKCU",
            RegistryPath = @"Software\Microsoft\Windows\CurrentVersion\Privacy",
            ValueName = "TailoredExperiencesWithDiagnosticDataEnabled",
            ValueKind = "DWord",
            RecommendedValue = 0,
            RecommendedStateText = "0 (выключено)"
        },
        new()
        {
            Id = "disable_content_delivery",
            Title = "Отключить доставку рекламного контента",
            Description = "Глобально запрещает доставку рекламного/предлагаемого контента.",
            Reason = "Снижает фоновую сетевую активность.",
            ExpectedEffect = "Меньше фоновых обращений к серверам Microsoft.",
            Risks = "Нет.",
            Category = TweakCategory.Safe,
            RequiresElevation = false,
            RegistryRoot = "HKCU",
            RegistryPath = @"Software\Microsoft\Windows\CurrentVersion\ContentDeliveryManager",
            ValueName = "ContentDeliveryAllowed",
            ValueKind = "DWord",
            RecommendedValue = 0,
            RecommendedStateText = "0 (выключено)"
        },
        new()
        {
            Id = "disable_silent_installed_apps",
            Title = "Отключить тихую установку рекламных приложений",
            Description = "Запрещает Windows тихо устанавливать предложенные приложения.",
            Reason = "Не даёт Windows ставить ненужные приложения без спроса.",
            ExpectedEffect = "Меньше мусорных приложений.",
            Risks = "Нет.",
            Category = TweakCategory.Safe,
            RequiresElevation = false,
            RegistryRoot = "HKCU",
            RegistryPath = @"Software\Microsoft\Windows\CurrentVersion\ContentDeliveryManager",
            ValueName = "SilentInstalledAppsEnabled",
            ValueKind = "DWord",
            RecommendedValue = 0,
            RecommendedStateText = "0 (выключено)"
        },
        new()
        {
            Id = "disable_consumer_experiences",
            Title = "Отключить потребительские предложения (требует прав)",
            Description = "Отключает Consumer Experiences для пользователя (HKLM).",
            Reason = "Отключает предустановку потребительских приложений.",
            ExpectedEffect = "Меньше предустановленных приложений.",
            Risks = "Нет. Применяется через привилегированный модуль (UAC).",
            Category = TweakCategory.Safe,
            RequiresElevation = true,
            RegistryRoot = "HKLM",
            RegistryPath = @"SOFTWARE\Policies\Microsoft\Windows\CloudContent",
            ValueName = "DisableWindowsConsumerFeatures",
            ValueKind = "DWord",
            RecommendedValue = 1,
            RecommendedStateText = "1 (включено ограничение)"
        },
        new()
        {
            Id = "disable_bing_search",
            Title = "Отключить веб-результаты Bing в поиске",
            Description = "Убирает результаты из интернета в поиске меню «Пуск».",
            Reason = "Локальный поиск быстрее и приватнее.",
            ExpectedEffect = "Мгновенный локальный поиск без сетевых запросов.",
            Risks = "Пропадут веб-результаты в поиске «Пуска».",
            Category = TweakCategory.Safe,
            RequiresElevation = false,
            RegistryRoot = "HKCU",
            RegistryPath = @"Software\Microsoft\Windows\CurrentVersion\Search",
            ValueName = "BingSearchEnabled",
            ValueKind = "DWord",
            RecommendedValue = 0,
            RecommendedStateText = "0 (выключено)"
        },
        new()
        {
            Id = "disable_lock_screen_tips",
            Title = "Отключить советы на экране блокировки",
            Description = "Отключает «интересные факты» и рекламу на экране блокировки.",
            Reason = "Экран блокировки без рекламы.",
            ExpectedEffect = "Меньше фоновых обращений.",
            Risks = "Нет.",
            Category = TweakCategory.Safe,
            RequiresElevation = false,
            RegistryRoot = "HKCU",
            RegistryPath = @"Software\Microsoft\Windows\CurrentVersion\ContentDeliveryManager",
            ValueName = "RotatingLockScreenEnabled",
            ValueKind = "DWord",
            RecommendedValue = 0,
            RecommendedStateText = "0 (выключено)"
        }
    };
}
