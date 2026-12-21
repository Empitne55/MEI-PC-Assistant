using System.ComponentModel;
using System.Globalization;
using System.Resources;

namespace MeiPcAssistant.Core.Localization;

/// <summary>
/// Единая точка доступа к локализованным строкам.
/// Строки хранятся в Resources/Strings.resx (английский, нейтральный) и
/// Resources/Strings.ru.resx (русский). Переключение языка применяется сразу,
/// без перезапуска приложения.
/// </summary>
public sealed class LocalizationManager : INotifyPropertyChanged
{
    public const string Russian = "ru";
    public const string English = "en";

    private static readonly ResourceManager ResourceManager =
        new("MeiPcAssistant.Core.Resources.Strings", typeof(LocalizationManager).Assembly);

    private CultureInfo _culture = new("en-US");

    public static LocalizationManager Instance { get; } = new();

    public event PropertyChangedEventHandler? PropertyChanged;
    public event EventHandler? LanguageChanged;

    public CultureInfo Culture => _culture;

    /// <summary>Код текущего языка: "ru" или "en".</summary>
    public string CurrentLanguage => _culture.TwoLetterISOLanguageName;

    /// <summary>Индексатор для привязок WPF: Path=[Key].</summary>
    public string this[string key] => Get(key);

    public string Get(string key)
    {
        if (string.IsNullOrWhiteSpace(key)) return string.Empty;
        return ResourceManager.GetString(key, _culture) ?? key;
    }

    /// <summary>Возвращает строку, если ключ существует в ресурсах, иначе false.</summary>
    public bool TryGet(string key, out string value)
    {
        if (string.IsNullOrWhiteSpace(key))
        {
            value = string.Empty;
            return false;
        }
        var found = ResourceManager.GetString(key, _culture);
        if (found is null)
        {
            value = key;
            return false;
        }
        value = found;
        return true;
    }

    public string Format(string key, params object?[] args)
        => string.Format(_culture, Get(key), args);

    /// <summary>Локализованное имя стандартной схемы питания по её GUID.</summary>
    public static string GetPowerPlanName(string? guid) => guid switch
    {
        "381b4222-f694-41f0-9685-ff5bb260df2e" => Instance.Get("PowerPlan_Balanced"),
        "8c5e7fda-e8bf-4a96-9a85-a6e23a8c635c" => Instance.Get("PowerPlan_HighPerformance"),
        "a1841308-3541-4fab-bc81-f71556f20b4a" => Instance.Get("PowerPlan_PowerSaver"),
        "ded574b5-45a0-4f42-8737-46345c09c238" => Instance.Get("PowerPlan_Ultimate"),
        _ => guid ?? ""
    };

    /// <summary>Применяет язык (ru/en). Без сохранения — сохранение выполняет вызывающий код.</summary>
    public void SetLanguage(string? language)
    {
        var normalized = NormalizeLanguage(language);
        if (string.Equals(_culture.Name, normalized.Name, StringComparison.OrdinalIgnoreCase))
            return;
        ApplyCulture(normalized);
    }

    /// <summary>Инициализация при старте приложения (без события об изменении).</summary>
    public void Initialize(string? language) => ApplyCulture(NormalizeLanguage(language));

    public static string DetectSystemLanguage()
    {
        var name = CultureInfo.InstalledUICulture.TwoLetterISOLanguageName;
        return string.Equals(name, Russian, StringComparison.OrdinalIgnoreCase) ? Russian : English;
    }

    /// <summary>Приводит код языка к поддерживаемому ("ru" или "en").</summary>
    public static string NormalizeLanguageCode(string? language)
    {
        if (!string.IsNullOrWhiteSpace(language) &&
            language.StartsWith(Russian, StringComparison.OrdinalIgnoreCase))
            return Russian;
        return English;
    }

    private static CultureInfo NormalizeLanguage(string? language)
    {
        var code = NormalizeLanguageCode(language);
        return code == Russian ? new CultureInfo("ru-RU") : new CultureInfo("en-US");
    }

    private void ApplyCulture(CultureInfo culture)
    {
        _culture = culture;
        CultureInfo.CurrentUICulture = culture;
        CultureInfo.CurrentCulture = culture;
        CultureInfo.DefaultThreadCurrentUICulture = culture;
        CultureInfo.DefaultThreadCurrentCulture = culture;
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs("Item[]"));
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Culture)));
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(CurrentLanguage)));
        LanguageChanged?.Invoke(this, EventArgs.Empty);
    }
}
