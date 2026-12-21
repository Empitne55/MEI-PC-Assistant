namespace MeiGamingOptimizer.Core.Contracts;
using MeiGamingOptimizer.Core.Models;

public interface IWindowsInfoService
{
    Task<WindowsInfo> GetWindowsInfoAsync(CancellationToken ct = default);
}
