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

    private async void OnUpdateAllClick(object sender, RoutedEventArgs e)
    {
        if (DataContext is not DriversViewModel vm) return;
        await ConfirmAndInstallBatchAsync(vm, vm.GetInstallableUpdates(), onlySelected: false);
    }

    private async void OnUpdateSelectedClick(object sender, RoutedEventArgs e)
    {
        if (DataContext is not DriversViewModel vm) return;
        await ConfirmAndInstallBatchAsync(vm, vm.GetSelectedUpdates(), onlySelected: true);
    }

    private async Task ConfirmAndInstallBatchAsync(
        DriversViewModel vm, IReadOnlyList<DriverCandidateItemViewModel> items, bool onlySelected)
    {
        var L = LocalizationManager.Instance;
        if (items.Count == 0)
        {
            MessageBox.Show(L.Get("Drivers_NoInstallableUpdates"), L.Get("Drivers_ConfirmInstallTitle"),
                MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        var titles = items.Take(15).Select(x => "• " + x.Title).ToList();
        if (items.Count > 15)
            titles.Add("… +" + (items.Count - 15).ToString());
        var message = L.Format("Drivers_ConfirmBatch", items.Count, string.Join(Environment.NewLine, titles));
        if (MessageBox.Show(message, L.Get("Drivers_ConfirmInstallTitle"),
                MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes)
            return;

        await vm.InstallBatchAsync(onlySelected);
    }

    private void OnCancelOperationClick(object sender, RoutedEventArgs e)
    {
        if (DataContext is DriversViewModel vm)
            vm.CancelOperationCommand.Execute(null);
    }

    private async void OnInstallOfflineSuitableClick(object sender, RoutedEventArgs e)
    {
        if (DataContext is not DriversViewModel vm) return;
        var count = vm.Offline.InstallableCount;
        if (count == 0) return;
        var L = LocalizationManager.Instance;
        if (MessageBox.Show(L.Format("DriversOffline_ConfirmInstallAll", count),
                L.Get("Drivers_ConfirmInstallTitle"), MessageBoxButton.YesNo,
                MessageBoxImage.Question) != MessageBoxResult.Yes)
            return;
        await vm.Offline.InstallSuitableAsync();
    }

    private async void OnInstallOfflineSelectedClick(object sender, RoutedEventArgs e)
    {
        if (DataContext is not DriversViewModel vm) return;
        var count = vm.Offline.SelectedInstallableCount;
        if (count == 0) return;
        var L = LocalizationManager.Instance;
        if (MessageBox.Show(L.Format("DriversOffline_ConfirmInstallSelected", count),
                L.Get("Drivers_ConfirmInstallTitle"), MessageBoxButton.YesNo,
                MessageBoxImage.Question) != MessageBoxResult.Yes)
            return;
        await vm.Offline.InstallSelectedAsync();
    }

    private async void OnInstallOfflineItemClick(object sender, RoutedEventArgs e)
    {
        if (DataContext is not DriversViewModel vm ||
            sender is not FrameworkElement element ||
            element.DataContext is not OfflineDriverItemViewModel item ||
            !item.IsInstallable)
            return;
        var L = LocalizationManager.Instance;
        if (MessageBox.Show(L.Format("DriversOffline_ConfirmInstallOne", item.PackageTitle, item.DeviceName),
                L.Get("Drivers_ConfirmInstallTitle"), MessageBoxButton.YesNo,
                MessageBoxImage.Question) != MessageBoxResult.Yes)
            return;
        await vm.Offline.InstallItemAsync(item);
    }

    private void OnOfflineCancelClick(object sender, RoutedEventArgs e)
    {
        if (DataContext is DriversViewModel vm)
            vm.Offline.Cancel();
    }

    private void OnOfflineDetailsClick(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement element && element.DataContext is OfflineDriverItemViewModel item)
            MessageBox.Show(item.DetailsText, LocalizationManager.Instance.Get("DriversOffline_DetailsTitle"),
                MessageBoxButton.OK, MessageBoxImage.Information);
    }
}
