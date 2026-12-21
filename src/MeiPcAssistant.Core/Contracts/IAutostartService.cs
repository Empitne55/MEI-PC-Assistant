namespace MeiPcAssistant.Core.Contracts;
using MeiPcAssistant.Core.Models;

public interface IAutostartService
{
    Task<List<AutostartEntry>> GetAutostartEntriesAsync(CancellationToken ct = default);
}
