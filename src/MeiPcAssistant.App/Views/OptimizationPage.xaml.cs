using System.Windows;
using System.Windows.Controls;
using MeiPcAssistant.App.ViewModels;
using MeiPcAssistant.Core.Localization;

namespace MeiPcAssistant.App.Views;

public partial class OptimizationPage : UserControl
{
    public OptimizationPage()
    {
        InitializeComponent();
    }

    private async void OnApplyAllSafeClick(object sender, RoutedEventArgs e)
    {
        if (DataContext is not OptimizationViewModel vm) return;
        var L = LocalizationManager.Instance;
        var result = MessageBox.Show(
            L.Get("Opt_ConfirmApplyAll"),
            L.Get("Opt_ConfirmApplyAllTitle"),
            MessageBoxButton.YesNo,
            MessageBoxImage.Question);
        if (result != MessageBoxResult.Yes) return;
        await vm.ApplyAllSafeAsync();
    }

    private async void OnRevertAllClick(object sender, RoutedEventArgs e)
    {
        if (DataContext is not OptimizationViewModel vm) return;
        var L = LocalizationManager.Instance;
        var result = MessageBox.Show(
            L.Get("Opt_ConfirmRevertAll"),
            L.Get("Opt_ConfirmRevertAllTitle"),
            MessageBoxButton.YesNo,
            MessageBoxImage.Warning);
        if (result != MessageBoxResult.Yes) return;
        await vm.RevertAllAsync();
    }
}
