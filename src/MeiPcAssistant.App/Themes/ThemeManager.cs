using System.Windows;
using System.Windows.Media;

namespace MeiPcAssistant.App.Themes;

/// <summary>
/// Переключает светлую и тёмную палитру во время работы приложения.
/// Все элементы интерфейса используют DynamicResource, поэтому смена кистей
/// в ресурсах приложения сразу обновляет всё открытое окно.
/// </summary>
public static class ThemeManager
{
    public const string Dark = "dark";
    public const string Light = "light";

    private static readonly IReadOnlyDictionary<string, string> DarkPalette = new Dictionary<string, string>
    {
        ["WindowBrush"] = "#0A0A0F",
        ["CardBrush"] = "#171721",
        ["CardHoverBrush"] = "#1E1E2B",
        ["AccentBrush"] = "#7B2FFF",
        ["AccentHoverBrush"] = "#9B5CFF",
        ["AccentDimBrush"] = "#2A1A4A",
        ["BorderBrush"] = "#2A2A3A",
        ["TextPrimaryBrush"] = "#EDEDF5",
        ["TextSecondaryBrush"] = "#9A9AA8",
        ["SuccessBrush"] = "#3DDC84",
        ["WarningBrush"] = "#FFB74D",
        ["DangerBrush"] = "#FF5252",
        ["InfoBrush"] = "#64B5F6",
        ["SidebarBrush"] = "#0D0D14",
        ["AccentGlowBrush"] = "#1B1033"
    };

    private static readonly IReadOnlyDictionary<string, string> LightPalette = new Dictionary<string, string>
    {
        ["WindowBrush"] = "#F5F2FB",
        ["CardBrush"] = "#FFFFFF",
        ["CardHoverBrush"] = "#F1ECFC",
        ["AccentBrush"] = "#6A2BE2",
        ["AccentHoverBrush"] = "#7F45F5",
        ["AccentDimBrush"] = "#EAE0FF",
        ["BorderBrush"] = "#D8D0E8",
        ["TextPrimaryBrush"] = "#1D152B",
        ["TextSecondaryBrush"] = "#675E7A",
        ["SuccessBrush"] = "#178A4C",
        ["WarningBrush"] = "#A65D00",
        ["DangerBrush"] = "#D32F2F",
        ["InfoBrush"] = "#175FBF",
        ["SidebarBrush"] = "#ECE6F8",
        ["AccentGlowBrush"] = "#E3D7FF"
    };

    public static string Current { get; private set; } = Dark;

    public static event EventHandler? ThemeChanged;

    public static string Normalize(string? theme) =>
        string.Equals(theme, Light, StringComparison.OrdinalIgnoreCase) ? Light : Dark;

    public static void Apply(string? theme)
    {
        var normalized = Normalize(theme);
        var palette = normalized == Light ? LightPalette : DarkPalette;
        var resources = Application.Current?.Resources;
        if (resources is not null)
        {
            foreach (var (key, hex) in palette)
            {
                var color = (Color)ColorConverter.ConvertFromString(hex);
                resources[key] = new SolidColorBrush(color);
            }
        }

        Current = normalized;
        ThemeChanged?.Invoke(null, EventArgs.Empty);
    }
}
