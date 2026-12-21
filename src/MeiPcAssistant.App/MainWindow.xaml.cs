using System.Windows;
using System.Windows.Interop;
using System.Windows.Markup;
using System.Runtime.InteropServices;
using MeiPcAssistant.App.Themes;
using MeiPcAssistant.Core.Localization;

namespace MeiPcAssistant.App;

public partial class MainWindow : Window
{
    private const int UseImmersiveDarkMode = 20;

    public MainWindow(IServiceProvider services)
    {
        InitializeComponent();
        ApplyLanguage();
        ApplyTitleBarTheme();
        LocalizationManager.Instance.LanguageChanged += OnLanguageChanged;
        ThemeManager.ThemeChanged += OnThemeChanged;
        SourceInitialized += (_, _) => ApplyTitleBarTheme();
        Closed += (_, _) =>
        {
            LocalizationManager.Instance.LanguageChanged -= OnLanguageChanged;
            ThemeManager.ThemeChanged -= OnThemeChanged;
        };
    }

    private void OnLanguageChanged(object? sender, EventArgs e) => ApplyLanguage();
    private void OnThemeChanged(object? sender, EventArgs e) => ApplyTitleBarTheme();

    private void ApplyLanguage()
        => Language = XmlLanguage.GetLanguage(LocalizationManager.Instance.Culture.IetfLanguageTag);

    private void ApplyTitleBarTheme()
    {
        var handle = new WindowInteropHelper(this).Handle;
        if (handle == IntPtr.Zero) return;
        var useDark = ThemeManager.Current == ThemeManager.Light ? 0 : 1;
        _ = DwmSetWindowAttribute(handle, UseImmersiveDarkMode, ref useDark, sizeof(int));
    }

    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int value, int size);
}
