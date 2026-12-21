using System.Windows;
using MeiPcAssistant.Core;
using MeiPcAssistant.Core.Contracts;
using MeiPcAssistant.Core.Localization;

namespace MeiPcAssistant.App.ViewModels;

public sealed class CommunityViewModel : ViewModelBase
{
    private readonly IExternalLinkService _links;
    private string _status = "";
    private string _statusKey = "";
    private object?[] _statusArgs = Array.Empty<object?>();

    public string IdeaTemplate => LocalizationManager.Instance.Get("Community_IdeaTemplate");
    public string BugTemplate =>
        LocalizationManager.Instance.Format(
            "Community_BugTemplate",
            Version,
            Environment.OSVersion.VersionString);

    public string Status { get => _status; private set => SetProperty(ref _status, value); }

    public RelayCommand OpenCommunityCommand { get; }
    public RelayCommand SuggestIdeaCommand { get; }
    public RelayCommand ReportBugCommand { get; }

    private string Version =>
        typeof(CommunityViewModel).Assembly.GetName().Version?.ToString(3) ?? "0.1.0";

    public CommunityViewModel(IExternalLinkService links)
    {
        _links = links;
        OpenCommunityCommand = new RelayCommand(OpenCommunity);
        SuggestIdeaCommand = new RelayCommand(() => CopyAndOpen(IdeaTemplate));
        ReportBugCommand = new RelayCommand(() => CopyAndOpen(BugTemplate));
    }

    private void OpenCommunity()
    {
        if (_links.Open(ApplicationLinks.Telegram))
            SetStatus("");
        else
            SetStatus("Community_OpenFailed");
    }

    private void CopyAndOpen(string template)
    {
        var copied = false;
        try
        {
            Clipboard.SetText(template);
            copied = true;
        }
        catch
        {
            // Буфер обмена может быть недоступен в другой сессии/песочнице.
        }

        var opened = _links.Open(ApplicationLinks.Telegram);
        if (copied && opened) SetStatus("Community_TemplateCopied");
        else if (copied) SetStatus("Community_OpenFailed");
        else if (opened) SetStatus("Community_CopyFailed");
        else SetStatus("Community_CopyAndOpenFailed");
    }

    private void SetStatus(string key, params object?[] args)
    {
        _statusKey = key;
        _statusArgs = args;
        Status = string.IsNullOrEmpty(key)
            ? ""
            : args.Length == 0
                ? LocalizationManager.Instance.Get(key)
                : LocalizationManager.Instance.Format(key, args);
    }

    protected override void OnLanguageChanged()
    {
        OnPropertyChanged(nameof(IdeaTemplate));
        OnPropertyChanged(nameof(BugTemplate));
        if (!string.IsNullOrEmpty(_statusKey))
        {
            Status = _statusArgs.Length == 0
                ? LocalizationManager.Instance.Get(_statusKey)
                : LocalizationManager.Instance.Format(_statusKey, _statusArgs);
        }
    }
}
