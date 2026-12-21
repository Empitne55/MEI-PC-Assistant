using System.Windows;
using System.Windows.Input;
using MeiPcAssistant.Core.Contracts;
using MeiPcAssistant.Core.Localization;
using MeiPcAssistant.Core.Models;

namespace MeiPcAssistant.App.Views;

public partial class NotificationWindow : Window
{
    private readonly IBackgroundCheckService _service;
    private readonly string[] _ids;
    private bool _openRequested;

    public NotificationWindow(BackgroundCheckResult result, IBackgroundCheckService service)
    {
        InitializeComponent();
        _service = service;
        _ids = result.NewUpdates
            .Select(KeyOf)
            .Where(id => !string.IsNullOrWhiteSpace(id))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToArray();

        MessageText.Text = LocalizationManager.Instance.Format("Notify_Message", result.NewUpdates.Count);
        var lines = result.NewUpdates
            .Take(6)
            .Select(u => "• " + (string.IsNullOrWhiteSpace(u.Title) ? u.UpdateId : u.Title));
        UpdatesText.Text = string.Join(Environment.NewLine, lines)
            + (result.NewUpdates.Count > 6 ? Environment.NewLine + "…" : "");

        PreviewKeyDown += (_, e) =>
        {
            if (e.Key == Key.Escape) Close();
        };
    }

    private static string KeyOf(DriverUpdateInfo update) =>
        string.IsNullOrWhiteSpace(update.UpdateId) ? update.Title : update.UpdateId;

    private void OnViewClick(object sender, RoutedEventArgs e)
    {
        _service.MarkNotified(_ids);
        _openRequested = true;
        Close();
    }

    private void OnInstallClick(object sender, RoutedEventArgs e)
    {
        _service.MarkNotified(_ids);
        _openRequested = true;
        Close();
    }

    private void OnRemindClick(object sender, RoutedEventArgs e)
    {
        _service.Snooze(_ids, TimeSpan.FromHours(24));
        Close();
    }

    private void OnIgnoreClick(object sender, RoutedEventArgs e)
    {
        _service.Ignore(_ids);
        Close();
    }

    private void OnCloseClick(object sender, RoutedEventArgs e) => Close();

    protected override void OnClosed(EventArgs e)
    {
        base.OnClosed(e);
        if (_openRequested)
            App.LaunchMainWindow("--open-drivers");
    }
}
