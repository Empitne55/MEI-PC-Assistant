namespace MeiPcAssistant.Core.Contracts;
using MeiPcAssistant.Core.Models;

public interface IHardwareInfoService
{
    Task<HardwareInfo> GetHardwareInfoAsync(CancellationToken ct = default);
}
