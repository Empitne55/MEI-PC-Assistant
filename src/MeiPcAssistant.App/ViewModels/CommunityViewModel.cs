using MeiPcAssistant.Core;
using MeiPcAssistant.Core.Contracts;
using MeiPcAssistant.Core.Localization;

namespace MeiPcAssistant.App.ViewModels;

public sealed class CommunityViewModel : ViewModelBase
{
    private readonly IExternalLinkService _links;
    private string _status = "";
    private string _statusKey = "";

    public string Status { get => _status; private set => SetProperty(ref _status, value); }

    public RelayCommand OpenCommunityCommand { get; }

    public CommunityViewModel(IExternalLinkService links)
    {
        _links = links;
        OpenCommunityCommand = new RelayCommand(OpenCommunity);
    }

    private void OpenCommunity()
    {
        if (_links.Open(ApplicationLinks.Telegram))
            SetStatus("");
        else
            SetStatus("Community_OpenFailed");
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
