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

        var candidate = item.MatchedCandidate;
        var L = LocalizationManager.Instance;
        var message = candidate is null
            ? L.Format("Drivers_ConfirmInstallLookup", item.Name)
            : L.Format("Drivers_ConfirmInstall", item.Name, candidate.Title);
        if (MessageBox.Show(message, L.Get("Drivers_ConfirmInstallTitle"),
                MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes)
            return;

        await vm.InstallDriverAsync(item);
    }

    private async void OnInstallCandidateClick(object sender, RoutedEventArgs e)
    {
        if (DataContext is not DriversViewModel vm ||
            sender is not FrameworkElement element ||
            element.DataContext is not DriverCandidateItemViewModel item ||
            !item.CanInstall)
            return;

        var L = LocalizationManager.Instance;
        if (MessageBox.Show(L.Format("Drivers_ConfirmUpdate", item.Title), L.Get("Drivers_ConfirmInstallTitle"),
                MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes)
            return;

        await vm.InstallCandidateAsync(item);
    }

    private async void OnInstallQueueClick(object sender, RoutedEventArgs e)
    {
        if (DataContext is not DriversViewModel vm || vm.QueueCount == 0) return;
        var L = LocalizationManager.Instance;
        if (MessageBox.Show(L.Format("Drivers_ConfirmQueue", vm.QueueCount), L.Get("Drivers_ConfirmInstallTitle"),
                MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes)
            return;

        await vm.InstallQueueAsync();
    }

    private void OnCancelOperationClick(object sender, RoutedEventArgs e)
    {
        if (DataContext is DriversViewModel vm)
            vm.CancelOperationCommand.Execute(null);
    }
}
