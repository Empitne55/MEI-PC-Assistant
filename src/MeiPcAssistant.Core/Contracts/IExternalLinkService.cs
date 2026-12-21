namespace MeiPcAssistant.Core.Contracts;

/// <summary>Открытие URL и штатных URI Windows (например, ms-settings:windowsupdate).</summary>
public interface IExternalLinkService
{
    bool Open(string target);
}
