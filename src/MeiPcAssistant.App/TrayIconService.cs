using System.Windows.Forms;
using MeiPcAssistant.Core.Localization;

namespace MeiPcAssistant.App;

/// <summary>Значок в системном трее и локализованное контекстное меню.</summary>
public sealed class TrayIconService : IDisposable
{
    private readonly NotifyIcon _icon;
    private readonly System.Drawing.Icon _trayIcon;
    private readonly ToolStripMenuItem _open;
    private readonly ToolStripMenuItem _checkDrivers;
    private readonly ToolStripMenuItem _recentUpdates;
    private readonly ToolStripMenuItem _settings;
    private readonly ToolStripMenuItem _pause;
    private readonly ToolStripMenuItem _resume;
    private readonly ToolStripMenuItem _exit;

    public TrayIconService(
        Action open,
        Action checkDrivers,
        Action recentUpdates,
        Action settings,
        Action pause,
        Action resume,
        Action exit)
    {
        _open = new ToolStripMenuItem();
        _open.Click += (_, _) => open();
        _checkDrivers = new ToolStripMenuItem();
        _checkDrivers.Click += (_, _) => checkDrivers();
        _recentUpdates = new ToolStripMenuItem();
        _recentUpdates.Click += (_, _) => recentUpdates();
        _settings = new ToolStripMenuItem();
        _settings.Click += (_, _) => settings();
        _pause = new ToolStripMenuItem();
        _pause.Click += (_, _) => pause();
        _resume = new ToolStripMenuItem();
        _resume.Click += (_, _) => resume();
        _exit = new ToolStripMenuItem();
        _exit.Click += (_, _) => exit();

        var menu = new ContextMenuStrip();
        menu.Items.AddRange(new ToolStripItem[]
        {
            _open,
            _checkDrivers,
            _recentUpdates,
            _settings,
            new ToolStripSeparator(),
            _pause,
            _resume,
            new ToolStripSeparator(),
            _exit
        });

        _trayIcon = LoadTrayIcon();
        _icon = new NotifyIcon
        {
            Icon = _trayIcon,
            Text = "MEI PC Assistant",
            Visible = true,
            ContextMenuStrip = menu
        };
        _icon.DoubleClick += (_, _) => open();

        UpdateTexts();
        LocalizationManager.Instance.LanguageChanged += OnLanguageChanged;
    }

    private static System.Drawing.Icon LoadTrayIcon()
    {
        try
        {
            var resource = System.Windows.Application.GetResourceStream(
                new Uri("pack://application:,,,/Assets/tray.ico", UriKind.Absolute));
            if (resource?.Stream is { } stream)
            {
                using (stream)
                    return new System.Drawing.Icon(stream);
            }
        }
        catch (Exception ex)
        {
            Serilog.Log.Warning(ex, "Tray icon resource could not be loaded; using the default icon");
        }

        return (System.Drawing.Icon)System.Drawing.SystemIcons.Application.Clone();
    }

    public void SetPaused(bool paused)
    {
        _pause.Enabled = !paused;
        _resume.Enabled = paused;
    }

    public void ShowBalloon(string title, string text)
    {
        _icon.ShowBalloonTip(3000, title, text, ToolTipIcon.Info);
    }

    private void UpdateTexts()
    {
        var L = LocalizationManager.Instance;
        _open.Text = L.Get("Tray_Open");
        _checkDrivers.Text = L.Get("Tray_CheckDrivers");
        _recentUpdates.Text = L.Get("Tray_RecentUpdates");
        _settings.Text = L.Get("Tray_Settings");
        _pause.Text = L.Get("Tray_Pause");
        _resume.Text = L.Get("Tray_Resume");
        _exit.Text = L.Get("Tray_Exit");
    }

    private void OnLanguageChanged(object? sender, EventArgs e) => UpdateTexts();

    public void Dispose()
    {
        LocalizationManager.Instance.LanguageChanged -= OnLanguageChanged;
        _icon.Visible = false;
        _icon.Dispose();
        _trayIcon.Dispose();
    }
}
