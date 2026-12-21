using System.Windows;
using System.Windows.Controls;
using MeiPcAssistant.App.ViewModels;
using MeiPcAssistant.Core.Localization;

namespace MeiPcAssistant.App.Views;

public partial class DriversPage : UserControl
{
    public DriversPage()
    {
        InitializeComponent();
    }

    private async void OnInstallDriverClick(object sender, RoutedEventArgs e)
    {
        if (DataContext is not DriversViewModel vm ||
            sender is not FrameworkElement element ||
            element.DataContext is not DeviceItemViewModel item)
            return;

        var update = item.MatchedUpdate;
        var L = LocalizationManager.Instance;
        var message = update is null
            ? L.Format("Drivers_ConfirmInstallLookup", item.Name)
            : L.Format("Drivers_ConfirmInstall", item.Name, update.Title);
        var answer = MessageBox.Show(
            message,
            L.Get("Drivers_ConfirmInstallTitle"),
            MessageBoxButton.YesNo,
            MessageBoxImage.Question);
        if (answer != MessageBoxResult.Yes) return;

        await vm.InstallDriverAsync(item);
    }

    private async void OnInstallUpdateClick(object sender, RoutedEventArgs e)
    {
        if (DataContext is not DriversViewModel vm ||
            sender is not FrameworkElement element ||
            element.DataContext is not DriverUpdateItemViewModel item ||
            !item.CanInstall)
            return;

        var L = LocalizationManager.Instance;
        var answer = MessageBox.Show(
            L.Format("Drivers_ConfirmUpdate", item.Title),
            L.Get("Drivers_ConfirmInstallTitle"),
            MessageBoxButton.YesNo,
            MessageBoxImage.Question);
        if (answer != MessageBoxResult.Yes) return;

        await vm.InstallUpdateAsync(item);
    }

    private void OnOpenDeviceSourceClick(object sender, RoutedEventArgs e)
    {
        if (DataContext is not DriversViewModel vm ||
            sender is not FrameworkElement element ||
            element.DataContext is not DeviceItemViewModel item)
            return;

        vm.OpenDeviceSourceCommand.Execute(item);
    }
}
