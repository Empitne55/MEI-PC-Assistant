using System.Windows;
using System.Windows.Controls;
using MeiPcAssistant.App.ViewModels;
using MeiPcAssistant.Core.Localization;

namespace MeiPcAssistant.App.Views;

public partial class SoftwareCatalogPage : UserControl
{
    public SoftwareCatalogPage()
    {
        InitializeComponent();
    }

    private async void OnInstallClick(object sender, RoutedEventArgs e)
    {
        if (sender is not Button { Tag: SoftwareItemViewModel item } ||
            DataContext is not SoftwareCatalogViewModel vm)
            return;

        var L = LocalizationManager.Instance;
        var package = string.IsNullOrWhiteSpace(item.PackageId) ? "—" : item.PackageId;
        var result = MessageBox.Show(
            L.Format("Software_ConfirmInstall", item.Name, package),
            L.Get("Software_ConfirmTitle"),
            MessageBoxButton.YesNo,
            MessageBoxImage.Question);
        if (result != MessageBoxResult.Yes)
            return;

        await vm.InstallAsync(item);
    }
}
