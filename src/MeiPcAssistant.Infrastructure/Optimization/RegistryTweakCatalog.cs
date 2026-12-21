using MeiPcAssistant.Core.Enums;
using MeiPcAssistant.Core.Localization;
using MeiPcAssistant.Core.Models;

namespace MeiPcAssistant.Infrastructure.Optimization;

/// <summary>Каталог безопасных системных настроек (проверенное подмножество).</summary>
public static class RegistryTweakCatalog
{
    /// <summary>Собирается заново на каждом обращении, чтобы карточки следовали за текущим языком.</summary>
    public static IReadOnlyList<TweakDefinition> All => Build();

    private static List<TweakDefinition> Build() => new()
    {
        new()
        {
            Id = "disable_start_suggestions",
            Title = LocalizationManager.Instance.Get("Tweak_disable_start_suggestions_Title"),
            Description = LocalizationManager.Instance.Get("Tweak_disable_start_suggestions_Description"),
            Reason = LocalizationManager.Instance.Get("Tweak_disable_start_suggestions_Reason"),
            ExpectedEffect = LocalizationManager.Instance.Get("Tweak_disable_start_suggestions_ExpectedEffect"),
            Risks = LocalizationManager.Instance.Get("Tweak_disable_start_suggestions_Risks"),
            Category = TweakCategory.Safe,
            RequiresElevation = false,
            RegistryRoot = "HKCU",
            RegistryPath = @"Software\Microsoft\Windows\CurrentVersion\ContentDeliveryManager",
            ValueName = "SystemPaneSuggestionsEnabled",
            ValueKind = "DWord",
            RecommendedValue = 0,
            RecommendedStateText = LocalizationManager.Instance.Get("Tweak_State_Disabled")
        },
        new()
        {
            Id = "disable_ads_explorer",
            Title = LocalizationManager.Instance.Get("Tweak_disable_ads_explorer_Title"),
            Description = LocalizationManager.Instance.Get("Tweak_disable_ads_explorer_Description"),
            Reason = LocalizationManager.Instance.Get("Tweak_disable_ads_explorer_Reason"),
            ExpectedEffect = LocalizationManager.Instance.Get("Tweak_disable_ads_explorer_ExpectedEffect"),
            Risks = LocalizationManager.Instance.Get("Tweak_disable_ads_explorer_Risks"),
            Category = TweakCategory.Safe,
            RequiresElevation = false,
            RegistryRoot = "HKCU",
            RegistryPath = @"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced",
            ValueName = "ShowSyncProviderNotifications",
            ValueKind = "DWord",
            RecommendedValue = 0,
            RecommendedStateText = LocalizationManager.Instance.Get("Tweak_State_Disabled")
        },
        new()
        {
            Id = "disable_tailored_experiences",
            Title = LocalizationManager.Instance.Get("Tweak_disable_tailored_experiences_Title"),
            Description = LocalizationManager.Instance.Get("Tweak_disable_tailored_experiences_Description"),
            Reason = LocalizationManager.Instance.Get("Tweak_disable_tailored_experiences_Reason"),
            ExpectedEffect = LocalizationManager.Instance.Get("Tweak_disable_tailored_experiences_ExpectedEffect"),
            Risks = LocalizationManager.Instance.Get("Tweak_disable_tailored_experiences_Risks"),
            Category = TweakCategory.Safe,
            RequiresElevation = false,
            RegistryRoot = "HKCU",
            RegistryPath = @"Software\Microsoft\Windows\CurrentVersion\Privacy",
            ValueName = "TailoredExperiencesWithDiagnosticDataEnabled",
            ValueKind = "DWord",
            RecommendedValue = 0,
            RecommendedStateText = LocalizationManager.Instance.Get("Tweak_State_Disabled")
        },
        new()
        {
            Id = "disable_content_delivery",
            Title = LocalizationManager.Instance.Get("Tweak_disable_content_delivery_Title"),
            Description = LocalizationManager.Instance.Get("Tweak_disable_content_delivery_Description"),
            Reason = LocalizationManager.Instance.Get("Tweak_disable_content_delivery_Reason"),
            ExpectedEffect = LocalizationManager.Instance.Get("Tweak_disable_content_delivery_ExpectedEffect"),
            Risks = LocalizationManager.Instance.Get("Tweak_disable_content_delivery_Risks"),
            Category = TweakCategory.Safe,
            RequiresElevation = false,
            RegistryRoot = "HKCU",
            RegistryPath = @"Software\Microsoft\Windows\CurrentVersion\ContentDeliveryManager",
            ValueName = "ContentDeliveryAllowed",
            ValueKind = "DWord",
            RecommendedValue = 0,
            RecommendedStateText = LocalizationManager.Instance.Get("Tweak_State_Disabled")
        },
        new()
        {
            Id = "disable_silent_installed_apps",
            Title = LocalizationManager.Instance.Get("Tweak_disable_silent_installed_apps_Title"),
            Description = LocalizationManager.Instance.Get("Tweak_disable_silent_installed_apps_Description"),
            Reason = LocalizationManager.Instance.Get("Tweak_disable_silent_installed_apps_Reason"),
            ExpectedEffect = LocalizationManager.Instance.Get("Tweak_disable_silent_installed_apps_ExpectedEffect"),
            Risks = LocalizationManager.Instance.Get("Tweak_disable_silent_installed_apps_Risks"),
            Category = TweakCategory.Safe,
            RequiresElevation = false,
            RegistryRoot = "HKCU",
            RegistryPath = @"Software\Microsoft\Windows\CurrentVersion\ContentDeliveryManager",
            ValueName = "SilentInstalledAppsEnabled",
            ValueKind = "DWord",
            RecommendedValue = 0,
            RecommendedStateText = LocalizationManager.Instance.Get("Tweak_State_Disabled")
        },
        new()
        {
            Id = "disable_consumer_experiences",
            Title = LocalizationManager.Instance.Get("Tweak_disable_consumer_experiences_Title"),
            Description = LocalizationManager.Instance.Get("Tweak_disable_consumer_experiences_Description"),
            Reason = LocalizationManager.Instance.Get("Tweak_disable_consumer_experiences_Reason"),
            ExpectedEffect = LocalizationManager.Instance.Get("Tweak_disable_consumer_experiences_ExpectedEffect"),
            Risks = LocalizationManager.Instance.Get("Tweak_disable_consumer_experiences_Risks"),
            Category = TweakCategory.Safe,
            RequiresElevation = true,
            RegistryRoot = "HKLM",
            RegistryPath = @"SOFTWARE\Policies\Microsoft\Windows\CloudContent",
            ValueName = "DisableWindowsConsumerFeatures",
            ValueKind = "DWord",
            RecommendedValue = 1,
            RecommendedStateText = LocalizationManager.Instance.Get("Tweak_State_RestrictionEnabled")
        },
        new()
        {
            Id = "disable_bing_search",
            Title = LocalizationManager.Instance.Get("Tweak_disable_bing_search_Title"),
            Description = LocalizationManager.Instance.Get("Tweak_disable_bing_search_Description"),
            Reason = LocalizationManager.Instance.Get("Tweak_disable_bing_search_Reason"),
            ExpectedEffect = LocalizationManager.Instance.Get("Tweak_disable_bing_search_ExpectedEffect"),
            Risks = LocalizationManager.Instance.Get("Tweak_disable_bing_search_Risks"),
            Category = TweakCategory.Safe,
            RequiresElevation = false,
            RegistryRoot = "HKCU",
            RegistryPath = @"Software\Microsoft\Windows\CurrentVersion\Search",
            ValueName = "BingSearchEnabled",
            ValueKind = "DWord",
            RecommendedValue = 0,
            RecommendedStateText = LocalizationManager.Instance.Get("Tweak_State_Disabled")
        },
        new()
        {
            Id = "disable_lock_screen_tips",
            Title = LocalizationManager.Instance.Get("Tweak_disable_lock_screen_tips_Title"),
            Description = LocalizationManager.Instance.Get("Tweak_disable_lock_screen_tips_Description"),
            Reason = LocalizationManager.Instance.Get("Tweak_disable_lock_screen_tips_Reason"),
            ExpectedEffect = LocalizationManager.Instance.Get("Tweak_disable_lock_screen_tips_ExpectedEffect"),
            Risks = LocalizationManager.Instance.Get("Tweak_disable_lock_screen_tips_Risks"),
            Category = TweakCategory.Safe,
            RequiresElevation = false,
            RegistryRoot = "HKCU",
            RegistryPath = @"Software\Microsoft\Windows\CurrentVersion\ContentDeliveryManager",
            ValueName = "RotatingLockScreenEnabled",
            ValueKind = "DWord",
            RecommendedValue = 0,
            RecommendedStateText = LocalizationManager.Instance.Get("Tweak_State_Disabled")
        }
    };
}
