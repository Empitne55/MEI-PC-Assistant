using System.Collections;
using System.Globalization;
using System.Resources;
using System.Text.RegularExpressions;
using MeiPcAssistant.Core.Localization;
using Xunit;

namespace MeiPcAssistant.Core.Tests;

public class LocalizationTests
{
    private static readonly ResourceManager Rm =
        new("MeiPcAssistant.Core.Resources.Strings", typeof(LocalizationManager).Assembly);

    private static readonly Regex Cyrillic = new("[А-Яа-яЁё]", RegexOptions.Compiled);

    [Fact]
    public void Resource_keys_match_between_english_and_russian()
    {
        var en = Rm.GetResourceSet(CultureInfo.InvariantCulture, createIfNotExists: true, tryParents: true);
        var ru = Rm.GetResourceSet(new CultureInfo("ru"), createIfNotExists: true, tryParents: true);

        Assert.NotNull(en);
        Assert.NotNull(ru);

        var enKeys = en!.Cast<DictionaryEntry>().Select(e => (string)e.Key).OrderBy(k => k, StringComparer.Ordinal).ToList();
        var ruKeys = ru!.Cast<DictionaryEntry>().Select(e => (string)e.Key).OrderBy(k => k, StringComparer.Ordinal).ToList();

        Assert.True(enKeys.Count > 200, "Expected a full localization catalog.");
        Assert.Equal(enKeys, ruKeys);
    }

    [Fact]
    public void English_resources_do_not_contain_cyrillic_except_native_language_name()
    {
        var en = Rm.GetResourceSet(CultureInfo.InvariantCulture, createIfNotExists: true, tryParents: true);
        Assert.NotNull(en);
        foreach (DictionaryEntry entry in en!)
        {
            var key = (string)entry.Key;
            if (key == "Language_Russian") continue;
            var value = entry.Value as string ?? "";
            Assert.False(Cyrillic.IsMatch(value), $"English resource '{key}' contains Cyrillic: {value}");
        }
    }

    [Fact]
    public void Russian_satellite_resources_are_loaded()
    {
        var ru = new CultureInfo("ru");
        Assert.Equal("Главная", Rm.GetString("Nav_Home", ru));
        Assert.Equal("Настройки", Rm.GetString("Nav_Settings", ru));
        Assert.Equal("Home", Rm.GetString("Nav_Home", CultureInfo.InvariantCulture));
    }

    [Fact]
    public void SetLanguage_switches_strings_and_raises_events_without_restart()
    {
        var manager = LocalizationManager.Instance;
        var original = manager.CurrentLanguage;
        manager.Initialize(LocalizationManager.English);

        var languageEvents = 0;
        var itemEvents = 0;
        EventHandler onLanguage = (_, _) => languageEvents++;
        System.ComponentModel.PropertyChangedEventHandler onProperty = (_, args) =>
        {
            if (args.PropertyName == "Item[]") itemEvents++;
        };

        manager.LanguageChanged += onLanguage;
        manager.PropertyChanged += onProperty;
        try
        {
            manager.SetLanguage(LocalizationManager.Russian);
            Assert.Equal("ru", manager.CurrentLanguage);
            Assert.Equal("Главная", manager["Nav_Home"]);
            Assert.True(languageEvents >= 1);
            Assert.True(itemEvents >= 1);

            manager.SetLanguage(LocalizationManager.English);
            Assert.Equal("en", manager.CurrentLanguage);
            Assert.Equal("Home", manager["Nav_Home"]);
        }
        finally
        {
            manager.LanguageChanged -= onLanguage;
            manager.PropertyChanged -= onProperty;
            manager.Initialize(original);
        }
    }

    [Fact]
    public void NormalizeLanguageCode_handles_supported_and_fallback_codes()
    {
        Assert.Equal("ru", LocalizationManager.NormalizeLanguageCode("ru"));
        Assert.Equal("ru", LocalizationManager.NormalizeLanguageCode("ru-RU"));
        Assert.Equal("ru", LocalizationManager.NormalizeLanguageCode("RU"));
        Assert.Equal("en", LocalizationManager.NormalizeLanguageCode("en-US"));
        Assert.Equal("en", LocalizationManager.NormalizeLanguageCode("de-DE"));
        Assert.Equal("en", LocalizationManager.NormalizeLanguageCode(null));
    }

    [Fact]
    public void TryGet_returns_false_for_missing_key_and_true_for_known_key()
    {
        var manager = LocalizationManager.Instance;
        var original = manager.CurrentLanguage;
        manager.Initialize(LocalizationManager.Russian);
        try
        {
            Assert.True(manager.TryGet("Nav_Home", out var localized));
            Assert.Equal("Главная", localized);

            Assert.False(manager.TryGet("__missing_key__", out var fallback));
            Assert.Equal("__missing_key__", fallback);
        }
        finally
        {
            manager.Initialize(original);
        }
    }

    [Fact]
    public void Power_plan_guid_maps_to_localized_name()
    {
        var manager = LocalizationManager.Instance;
        var original = manager.CurrentLanguage;
        try
        {
            manager.Initialize(LocalizationManager.Russian);
            Assert.Equal("Сбалансированный",
                LocalizationManager.GetPowerPlanName("381b4222-f694-41f0-9685-ff5bb260df2e"));

            manager.Initialize(LocalizationManager.English);
            Assert.Equal("Balanced",
                LocalizationManager.GetPowerPlanName("381b4222-f694-41f0-9685-ff5bb260df2e"));
            Assert.Equal("some-guid", LocalizationManager.GetPowerPlanName("some-guid"));
        }
        finally
        {
            manager.Initialize(original);
        }
    }
}
