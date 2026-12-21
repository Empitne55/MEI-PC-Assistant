namespace MeiPcAssistant.Core.Contracts;
using MeiPcAssistant.Core.Models;

public interface IWindowsInfoService
{
    Task<WindowsInfo> GetWindowsInfoAsync(CancellationToken ct = default);
}
