namespace MeiGamingOptimizer.Core.Contracts;
using MeiGamingOptimizer.Core.Models;

public interface IAutostartService
{
    Task<List<AutostartEntry>> GetAutostartEntriesAsync(CancellationToken ct = default);
}
