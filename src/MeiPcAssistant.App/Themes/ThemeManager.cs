using System.Windows;

namespace MeiPcAssistant.App.Themes;

/// <summary>
/// Переключает светлую и тёмную тему заменой словаря Theme.*.xaml.
/// Все элементы интерфейса используют DynamicResource, поэтому новая тема
/// применяется ко всем открытым окнам, включая пользовательские графики.
/// </summary>
public static class ThemeManager
{
    public const string Dark = "dark";
    public const string Light = "light";

    public static string Current { get; private set; } = Dark;

    public static event EventHandler? ThemeChanged;

    public static string Normalize(string? theme) =>
        string.Equals(theme, Light, StringComparison.OrdinalIgnoreCase) ? Light : Dark;

    public static void Apply(string? theme)
    {
        var normalized = Normalize(theme);
        var app = Application.Current;
        if (app is not null)
        {
            var merged = app.Resources.MergedDictionaries;
            for (var i = merged.Count - 1; i >= 0; i--)
            {
                var source = merged[i].Source?.OriginalString ?? "";
                if (source.EndsWith("Theme.Dark.xaml", StringComparison.OrdinalIgnoreCase) ||
                    source.EndsWith("Theme.Light.xaml", StringComparison.OrdinalIgnoreCase))
                    merged.RemoveAt(i);
            }

            var fileName = normalized == Light ? "Theme.Light.xaml" : "Theme.Dark.xaml";
            merged.Add(new ResourceDictionary
            {
                Source = new Uri($"pack://application:,,,/Resources/{fileName}", UriKind.Absolute)
            });
        }

        Current = normalized;
        ThemeChanged?.Invoke(null, EventArgs.Empty);
    }
}
