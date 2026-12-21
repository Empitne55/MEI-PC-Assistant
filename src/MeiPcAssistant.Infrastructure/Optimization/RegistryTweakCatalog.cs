using MeiPcAssistant.Core.Enums;
using MeiPcAssistant.Core.Localization;
using MeiPcAssistant.Core.Models;

namespace MeiPcAssistant.Infrastructure.Optimization;

/// <summary>Каталог безопасных системных настроек (проверенное подмножество).</summary>
public static class RegistryTweakCatalog
{
    private const string ContentDelivery = @"Software\Microsoft\Windows\CurrentVersion\ContentDeliveryManager";
    private const string ExplorerAdvanced = @"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced";

    /// <summary>Собирается заново на каждом обращении, чтобы карточки следовали за текущим языком.</summary>
    public static IReadOnlyList<TweakDefinition> All => Build();

    private static LocalizationManager L => LocalizationManager.Instance;

    private static List<TweakDefinition> Build() => new()
    {
        // Реклама и рекомендации
        Tweak("disable_start_suggestions", TweakCategory.Safe, TweakGroup.AdsAndRecommendations,
            "HKCU", ContentDelivery, "SystemPaneSuggestionsEnabled", 0, "Tweak_State_Disabled"),
        Tweak("disable_ads_explorer", TweakCategory.Safe, TweakGroup.AdsAndRecommendations,
            "HKCU", ExplorerAdvanced, "ShowSyncProviderNotifications", 0, "Tweak_State_Disabled"),
        Tweak("disable_content_delivery", TweakCategory.Safe, TweakGroup.AdsAndRecommendations,
            "HKCU", ContentDelivery, "ContentDeliveryAllowed", 0, "Tweak_State_Disabled"),
        Tweak("disable_silent_installed_apps", TweakCategory.Safe, TweakGroup.AdsAndRecommendations,
            "HKCU", ContentDelivery, "SilentInstalledAppsEnabled", 0, "Tweak_State_Disabled"),
        Tweak("disable_consumer_experiences", TweakCategory.Safe, TweakGroup.AdsAndRecommendations,
            "HKLM", @"SOFTWARE\Policies\Microsoft\Windows\CloudContent", "DisableWindowsConsumerFeatures", 1,
            "Tweak_State_RestrictionEnabled", requiresElevation: true),
        Tweak("disable_bing_search", TweakCategory.Safe, TweakGroup.AdsAndRecommendations,
            "HKCU", @"Software\Microsoft\Windows\CurrentVersion\Search", "BingSearchEnabled", 0, "Tweak_State_Disabled"),
        Tweak("disable_lock_screen_tips", TweakCategory.Safe, TweakGroup.AdsAndRecommendations,
            "HKCU", ContentDelivery, "RotatingLockScreenEnabled", 0, "Tweak_State_Disabled"),
        Tweak("disable_settings_recommendations", TweakCategory.Safe, TweakGroup.AdsAndRecommendations,
            "HKCU", ContentDelivery, "SubscribedContent-338388Enabled", 0, "Tweak_State_Disabled"),
        Tweak("disable_settings_tips", TweakCategory.Safe, TweakGroup.AdsAndRecommendations,
            "HKCU", ContentDelivery, "SubscribedContent-338389Enabled", 0, "Tweak_State_Disabled"),
        Tweak("disable_settings_suggestions", TweakCategory.Safe, TweakGroup.AdsAndRecommendations,
            "HKCU", ContentDelivery, "SubscribedContent-338393Enabled", 0, "Tweak_State_Disabled"),
        Tweak("disable_settings_notifications_694", TweakCategory.Safe, TweakGroup.AdsAndRecommendations,
            "HKCU", ContentDelivery, "SubscribedContent-353694Enabled", 0, "Tweak_State_Disabled"),
        Tweak("disable_settings_notifications_696", TweakCategory.Safe, TweakGroup.AdsAndRecommendations,
            "HKCU", ContentDelivery, "SubscribedContent-353696Enabled", 0, "Tweak_State_Disabled"),
        Tweak("disable_start_recommendations", TweakCategory.Safe, TweakGroup.AdsAndRecommendations,
            "HKCU", ExplorerAdvanced, "Start_IrisRecommendations", 0, "Tweak_State_Disabled",
            windows11Only: true),

        // Приватность
        Tweak("disable_tailored_experiences", TweakCategory.Safe, TweakGroup.Privacy,
            "HKCU", @"Software\Microsoft\Windows\CurrentVersion\Privacy",
            "TailoredExperiencesWithDiagnosticDataEnabled", 0, "Tweak_State_Disabled"),
        Tweak("disable_advertising_id", TweakCategory.Safe, TweakGroup.Privacy,
            "HKCU", @"Software\Microsoft\Windows\CurrentVersion\AdvertisingInfo", "Enabled", 0,
            "Tweak_State_Disabled"),

        // Copilot / AI
        Tweak("disable_copilot_button", TweakCategory.Safe, TweakGroup.Copilot,
            "HKCU", ExplorerAdvanced, "ShowCopilotButton", 0, "Tweak_State_Disabled",
            windows11Only: true),

        // Фоновая активность приложений (индивидуальная настройка с предупреждением о рисках)
        Tweak("disable_background_apps", TweakCategory.Individual, TweakGroup.BackgroundApps,
            "HKCU", @"Software\Microsoft\Windows\CurrentVersion\BackgroundAccessApplications",
            "GlobalUserDisabled", 1, "Tweak_State_RestrictionEnabled")
    };

    private static TweakDefinition Tweak(
        string id, TweakCategory category, TweakGroup group,
        string root, string path, string valueName, object recommendedValue, string stateKey,
        bool requiresElevation = false, bool windows11Only = false) => new()
    {
        Id = id,
        Title = L.Get($"Tweak_{id}_Title"),
        Description = L.Get($"Tweak_{id}_Description"),
        Reason = L.Get($"Tweak_{id}_Reason"),
        ExpectedEffect = L.Get($"Tweak_{id}_ExpectedEffect"),
        Risks = L.Get($"Tweak_{id}_Risks"),
        Category = category,
        Group = group,
        RequiresElevation = requiresElevation,
        Windows11Only = windows11Only,
        RegistryRoot = root,
        RegistryPath = path,
        ValueName = valueName,
        ValueKind = "DWord",
        RecommendedValue = recommendedValue,
        RecommendedStateText = L.Get(stateKey)
    };
}
