namespace MeiGamingOptimizer.Core.Contracts;
using MeiGamingOptimizer.Core.Models;

public interface IHardwareInfoService
{
    Task<HardwareInfo> GetHardwareInfoAsync(CancellationToken ct = default);
}
