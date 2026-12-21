using MeiPcAssistant.Core;
using MeiPcAssistant.Core.Contracts;
using MeiPcAssistant.Core.Localization;

namespace MeiPcAssistant.App.ViewModels;

public sealed class SupportViewModel : ViewModelBase
{
    private readonly IExternalLinkService _links;
    private string _status = "";
    private string _statusKey = "";

    public string Status { get => _status; private set => SetProperty(ref _status, value); }
    public RelayCommand SupportCommand { get; }
    public RelayCommand OpenGitHubCommand { get; }
    public RelayCommand OpenTelegramCommand { get; }

    public SupportViewModel(IExternalLinkService links)
    {
        _links = links;
        SupportCommand = new RelayCommand(() => Open(ApplicationLinks.Donation));
        OpenGitHubCommand = new RelayCommand(() => Open(ApplicationLinks.GitHub));
        OpenTelegramCommand = new RelayCommand(() => Open(ApplicationLinks.Telegram));
    }

    private void Open(string url)
    {
        if (_links.Open(url))
            SetStatus("");
        else
            SetStatus("Support_OpenFailed");
    }

    private void SetStatus(string key)
    {
        _statusKey = key;
        Status = string.IsNullOrEmpty(key) ? "" : LocalizationManager.Instance.Get(key);
    }

    protected override void OnLanguageChanged()
    {
        if (!string.IsNullOrEmpty(_statusKey))
            Status = LocalizationManager.Instance.Get(_statusKey);
    }
}
