using System.Windows;
using System.Windows.Markup;
using MeiPcAssistant.Core.Localization;

namespace MeiPcAssistant.App;

public partial class MainWindow : Window
{
    public MainWindow(IServiceProvider services)
    {
        InitializeComponent();
        ApplyLanguage();
        LocalizationManager.Instance.LanguageChanged += OnLanguageChanged;
        Closed += (_, _) => LocalizationManager.Instance.LanguageChanged -= OnLanguageChanged;
    }

    private void OnLanguageChanged(object? sender, EventArgs e) => ApplyLanguage();

    private void ApplyLanguage()
        => Language = XmlLanguage.GetLanguage(LocalizationManager.Instance.Culture.IetfLanguageTag);
}
